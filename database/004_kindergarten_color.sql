/*
    004 - A theme color for each kindergarten.
    Run after 003. The color marks the kindergarten across the screens
    (cards, headers, badges), so it is easy to tell the kindergartens apart.
    Stored as a "#RRGGBB" hex string; NULL = the default gold.
*/
USE KindergartenManager;
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

ALTER TABLE dbo.Kindergartens ADD ThemeColor CHAR(7) NULL
    CONSTRAINT CK_Kindergartens_ThemeColor CHECK (
        ThemeColor LIKE '#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]');
GO

-- Sample colors for the two sample kindergartens.
UPDATE dbo.Kindergartens SET ThemeColor = '#D9A21B' WHERE Name = N'גן החמניות';
UPDATE dbo.Kindergartens SET ThemeColor = '#8E6FB5' WHERE Name = N'גן הפרפרים';

COMMIT TRANSACTION;
GO
