-- Optional: manual schema for MySQL 8 / MariaDB 10.5+.
-- The API creates these tables automatically on first start (Database:AutoCreate = true),
-- so you only need this file if you prefer to create the tables yourself
-- (then set Database:AutoCreate to false).

CREATE TABLE IF NOT EXISTS employees (
  id                    INT          NOT NULL AUTO_INCREMENT,
  employee_number       VARCHAR(50)  NOT NULL,
  name                  VARCHAR(200) NOT NULL,
  password_hash         VARCHAR(100) NOT NULL,
  role                  VARCHAR(20)  NOT NULL,
  device_public_key     VARCHAR(500) NULL,
  is_active             TINYINT(1)   NOT NULL,
  must_change_password  TINYINT(1)   NOT NULL,
  PRIMARY KEY (id),
  UNIQUE KEY IX_employees_employee_number (employee_number)
);

CREATE TABLE IF NOT EXISTS attendance (
  id              INT         NOT NULL AUTO_INCREMENT,
  employee_id     INT         NOT NULL,
  work_date       DATE        NOT NULL,
  check_in        DATETIME(6) NULL,
  check_out       DATETIME(6) NULL,
  is_late         TINYINT(1)  NOT NULL,
  is_early_leave  TINYINT(1)  NOT NULL,
  PRIMARY KEY (id),
  UNIQUE KEY IX_attendance_employee_id_work_date (employee_id, work_date),
  KEY IX_attendance_work_date (work_date),
  CONSTRAINT FK_attendance_employees FOREIGN KEY (employee_id) REFERENCES employees (id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS challenges (
  id           INT          NOT NULL AUTO_INCREMENT,
  employee_id  INT          NOT NULL,
  nonce        VARCHAR(100) NOT NULL,
  expires_at   DATETIME(6)  NOT NULL,
  used         TINYINT(1)   NOT NULL,
  PRIMARY KEY (id),
  KEY IX_challenges_employee_id_nonce (employee_id, nonce)
);

CREATE TABLE IF NOT EXISTS settings (
  id             INT    NOT NULL,
  work_start     TIME(6) NOT NULL,
  work_end       TIME(6) NOT NULL,
  grace_minutes  INT    NOT NULL,
  office_lat     DOUBLE NOT NULL,
  office_lng     DOUBLE NOT NULL,
  radius_m       INT    NOT NULL,
  PRIMARY KEY (id)
);
-- The settings row and the first admin are seeded by the API at startup (see Seed section in appsettings.json).
