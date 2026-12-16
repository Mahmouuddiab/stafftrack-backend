using System.IdentityModel.Tokens.Jwt;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using AttendanceApi.Data;
using AttendanceApi.Infrastructure;
using AttendanceApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// ---------------------------------------------------------------- database (MySQL / MariaDB)
var connectionString = cfg.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing.");
// e.g. "8.0.36-mysql" or "10.6.0-mariadb" - set explicitly so startup never needs a live connection
var serverVersion = ServerVersion.Parse(cfg["Database:ServerVersion"] ?? "8.0.36-mysql");

builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseMySql(connectionString, serverVersion, my => my.EnableRetryOnFailure(3)));

// ---------------------------------------------------------------- services
builder.Services.AddSingleton<ClockService>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddScoped<AttendanceService>();

// ---------------------------------------------------------------- JWT auth
var jwtKey = cfg["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be set and at least 32 characters long.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // keep short claim names: sub, name, role
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = cfg["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = cfg["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = JwtRegisteredClaimNames.Name,
            RoleClaimType = "role"
        };
        o.Events = new JwtBearerEvents
        {
            // On every request: reject deactivated accounts immediately and take the role / "must change password"
            // state from the database, so admin changes apply without waiting for the token to expire.
            OnTokenValidated = async ctx =>
            {
                var sub = ctx.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
                if (!int.TryParse(sub, out var id)) { ctx.Fail("Invalid token."); return; }

                var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var emp = await db.Employees.AsNoTracking()
                    .Where(e => e.Id == id)
                    .Select(e => new { e.IsActive, e.Role, e.MustChangePassword })
                    .FirstOrDefaultAsync();

                if (emp == null || !emp.IsActive) { ctx.Fail("Account disabled."); return; }

                var identity = (ClaimsIdentity)ctx.Principal!.Identity!;
                foreach (var c in identity.FindAll("role").ToList()) identity.RemoveClaim(c);
                identity.AddClaim(new Claim("role", emp.Role));
                if (emp.MustChangePassword) identity.AddClaim(new Claim("must_change", "true"));
            }
        };
    });

builder.Services.AddAuthorization(o =>
{
    // "Ready" = logged in AND already changed the first-login password
    o.AddPolicy("Ready", p => p
        .RequireAuthenticatedUser()
        .RequireAssertion(c => !c.User.HasClaim("must_change", "true")));

    o.AddPolicy("AdminReady", p => p
        .RequireAuthenticatedUser()
        .RequireRole("Admin")
        .RequireAssertion(c => !c.User.HasClaim("must_change", "true")));
});

// ---------------------------------------------------------------- MVC + Swagger
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Simple Attendance API",
        Version = "v1",
        Description = "ASP.NET Core Web API + MySQL. Log in with POST /api/v1/auth/login, copy the token, " +
                      "click the Authorize button and paste it (just the token, no 'Bearer ')."
    });

    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Paste the JWT token returned by /auth/login",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    o.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });

    var xml = Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetExecutingAssembly().GetName().Name}.xml");
    if (File.Exists(xml)) o.IncludeXmlComments(xml);
});

var app = builder.Build();

// ---------------------------------------------------------------- pipeline
app.UseMiddleware<ErrorHandlingMiddleware>();

if (cfg.GetValue("Swagger:Enabled", true)) // set Swagger:Enabled=false in production when you no longer need it
{
    app.UseSwagger();
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("v1/swagger.json", "Simple Attendance API v1");
        o.DisplayRequestDuration();
    });
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await DbInitializer.InitializeAsync(app.Services);

app.Run();
