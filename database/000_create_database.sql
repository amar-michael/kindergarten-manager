/*
    000 - Create the database.
    Run once, connected to the server (any database).

    Hebrew_100_CI_AS: Hebrew sorting rules, case-insensitive, accent-sensitive.
    It makes ORDER BY on Hebrew names sort the way people expect.
*/
IF DB_ID(N'KindergartenManager') IS NOT NULL
BEGIN
    RAISERROR(N'Database KindergartenManager already exists. Nothing was changed.', 16, 1);
    RETURN;
END;

CREATE DATABASE KindergartenManager COLLATE Hebrew_100_CI_AS;
GO
