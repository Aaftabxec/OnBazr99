-- Adds (or promotes) an internal staff user. Idempotent; safe to re-run.
-- Run against the PRODUCTION OnBazr database until the in-app staff management feature exists (see README).
-- Role values: 'Manager' (staff) or 'Admin'. Email must be lower-case, matching User.NormalizeEmail.
DECLARE @Email nvarchar(254) = N'staff@example.com';
DECLARE @DisplayName nvarchar(120) = N'Aaftab';
DECLARE @Role nvarchar(20) = N'Manager';

IF EXISTS (SELECT 1 FROM Users WHERE Email = @Email)
    UPDATE Users SET Role = @Role, IsActive = 1 WHERE Email = @Email;
ELSE
    INSERT INTO Users (Id, Email, DisplayName, Role, IsActive, CreatedAt)
    VALUES (NEWID(), @Email, @DisplayName, @Role, 1, SYSDATETIMEOFFSET());

SELECT Id, Email, DisplayName, Role, IsActive FROM Users WHERE Email = @Email;
