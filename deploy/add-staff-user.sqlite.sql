-- SQLite version of add-staff-user.sql, for the temporary SQLite database (Azure uses it today).
-- Adds (or promotes) an internal staff user. Idempotent; safe to re-run.
-- Edit the three values below. Role is 'Manager' or 'Admin'. The app must have created the database already.
-- Run it with any SQLite client against the database file, for example:
--   sqlite3 onbazr.db < add-staff-user.sqlite.sql
-- On Azure the file is /home/data/onbazr.db. Back it up first, and do not overwrite a newer copy with an older one.
-- For a first Admin only, the Seed__AdminEmail app setting does the same without SQL (new emails only).

CREATE TEMP TABLE staff (Email TEXT, DisplayName TEXT, Role TEXT);
INSERT INTO staff VALUES ('person@example.com', 'Full Name', 'Manager');
UPDATE staff SET Email = lower(trim(Email));

UPDATE Users SET Role = (SELECT Role FROM staff), IsActive = 1
WHERE Email = (SELECT Email FROM staff);

-- Id is an upper case GUID and CreatedAt is the app's numeric date format (UTC).
INSERT INTO Users (Id, Email, DisplayName, Role, IsActive, CreatedAt)
SELECT upper(hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' ||
             substr('89AB', abs(random() % 4) + 1, 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))),
       Email, DisplayName, Role, 1,
       ((CAST(strftime('%s', 'now') AS INTEGER) * 10000000 + 621355968000000000) / 1000) * 2048
FROM staff WHERE Email NOT IN (SELECT Email FROM Users);

SELECT Email, DisplayName, Role, IsActive FROM Users WHERE Email = (SELECT Email FROM staff);
DROP TABLE staff;
