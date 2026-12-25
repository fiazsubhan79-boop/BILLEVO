CREATE DATABASE Billevo;
USE Billevo;
CREATE TABLE Users (
    user_id INT IDENTITY(1,1) PRIMARY KEY,
    name NVARCHAR(100) NOT NULL,
    email NVARCHAR(150) NOT NULL UNIQUE,
    password_hash NVARCHAR(255) NOT NULL,
    is_verified BIT NOT NULL DEFAULT 0
);

CREATE TABLE OTP (
    otp_id INT IDENTITY(1,1) PRIMARY KEY,
    user_id INT NOT NULL,
    verification_code NVARCHAR(20) NOT NULL,
    expiry_time DATETIME NOT NULL,
    used_status BIT NOT NULL DEFAULT 0,
    purpose NVARCHAR(50) NOT NULL,
    CONSTRAINT FK_OTP FOREIGN KEY (user_id)
        REFERENCES Users(user_id) ON DELETE CASCADE
);

CREATE TABLE Subscriptions (
    subscription_id INT IDENTITY(1,1) PRIMARY KEY,
    user_id INT NOT NULL,
    name NVARCHAR(100) NOT NULL,
    amount DECIMAL(18, 2) NOT NULL,
    billing_cycle NVARCHAR(30) NOT NULL,
    due_date DATE NOT NULL,
    status NVARCHAR(30) NOT NULL DEFAULT 'Active',
    CONSTRAINT FK_Subscriptions_Users FOREIGN KEY (user_id)
        REFERENCES Users(user_id) ON DELETE CASCADE
);

CREATE TABLE Bills (
    bill_id INT IDENTITY(1,1) PRIMARY KEY,
    user_id INT NOT NULL,
    subscription_id INT NULL,
    amount DECIMAL(18, 2) NOT NULL,
    due_date DATE NOT NULL,
    status NVARCHAR(30) NOT NULL DEFAULT 'Unpaid',
    CONSTRAINT FK_Bills_Users FOREIGN KEY (user_id)
        REFERENCES Users(user_id) ON DELETE NO ACTION,
    CONSTRAINT FK_Bills_Subscriptions FOREIGN KEY (subscription_id)
        REFERENCES Subscriptions(subscription_id) ON DELETE SET NULL
);

CREATE TABLE Payments (
    payment_id INT IDENTITY(1,1) PRIMARY KEY,
    bill_id INT NOT NULL,
    payment_date DATETIME NOT NULL DEFAULT GETDATE(),
    amount DECIMAL(18, 2) NOT NULL,
    CONSTRAINT FK_Payments_Bills FOREIGN KEY (bill_id)
        REFERENCES Bills(bill_id) ON DELETE CASCADE
);

CREATE TABLE Budget (
    budget_id INT IDENTITY(1,1) PRIMARY KEY,
    user_id INT NOT NULL UNIQUE,
    monthly_spending_limit DECIMAL(18, 2) NOT NULL,
    CONSTRAINT FK_Budget_Users FOREIGN KEY (user_id)
        REFERENCES Users(user_id) ON DELETE CASCADE
);

CREATE TABLE Reminders (
    reminder_id INT IDENTITY(1,1) PRIMARY KEY,
    bill_id INT NOT NULL,
    reminder_date DATETIME NOT NULL,
    type NVARCHAR(50) NOT NULL,
    is_sent BIT NOT NULL DEFAULT 0,
    CONSTRAINT FK_Reminders_Bills FOREIGN KEY (bill_id)
        REFERENCES Bills(bill_id) ON DELETE CASCADE
);

USE Billevo;

SELECT TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE';
select * from Reminders;


select * from Subscriptions;
--1
select * from Users;
delete from Users
where user_id = 1;
--2
select * from OTP;

UPDATE Users
SET name = 'Subhan'
WHERE user_id = 2;

select * from Reminders;