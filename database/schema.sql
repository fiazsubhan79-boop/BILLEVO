-- Microsoft SQL Server (T-SQL)

CREATE TABLE users (
    user_id        INT IDENTITY(1,1) PRIMARY KEY,
    name           VARCHAR(100) NOT NULL,
    email          VARCHAR(255) NOT NULL UNIQUE,
    password_hash  VARCHAR(255) NOT NULL
);

CREATE TABLE otp (
    otp_id             INT IDENTITY(1,1) PRIMARY KEY,
    user_id            INT NOT NULL,
    verification_code  VARCHAR(10) NOT NULL,
    expiry_time        DATETIME2 NOT NULL,
    used_status        BIT NOT NULL DEFAULT 0,
    FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE
);

CREATE TABLE subscriptions (
    subscription_id  INT IDENTITY(1,1) PRIMARY KEY,
    user_id          INT NOT NULL,
    name             VARCHAR(100) NOT NULL,
    amount           DECIMAL(10,2) NOT NULL CHECK (amount >= 0),
    billing_cycle    VARCHAR(20) NOT NULL,
    due_date         DATE NOT NULL,
    status           VARCHAR(20) NOT NULL DEFAULT 'Active',
    FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE
);

CREATE TABLE bills (
    bill_id   INT IDENTITY(1,1) PRIMARY KEY,
    user_id   INT NOT NULL,
    amount    DECIMAL(10,2) NOT NULL CHECK (amount >= 0),
    due_date  DATE NOT NULL,
    status    VARCHAR(10) NOT NULL DEFAULT 'Unpaid'
              CHECK (status IN ('Paid', 'Unpaid')),
    FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE
);

CREATE TABLE budget (
    budget_id               INT IDENTITY(1,1) PRIMARY KEY,
    user_id                 INT NOT NULL UNIQUE,  -- one budget per user
    monthly_spending_limit  DECIMAL(10,2) NOT NULL CHECK (monthly_spending_limit >= 0),
    FOREIGN KEY (user_id) REFERENCES users(user_id) ON DELETE CASCADE
);

CREATE TABLE payments (
    payment_id    INT IDENTITY(1,1) PRIMARY KEY,
    bill_id       INT NOT NULL UNIQUE,  -- zero or one payment per bill
    payment_date  DATE NOT NULL,
    amount        DECIMAL(10,2) NOT NULL CHECK (amount > 0),
    FOREIGN KEY (bill_id) REFERENCES bills(bill_id) ON DELETE CASCADE
);

CREATE TABLE reminders (
    reminder_id    INT IDENTITY(1,1) PRIMARY KEY,
    bill_id        INT NOT NULL,
    reminder_date  DATE NOT NULL,
    type           VARCHAR(20) NOT NULL
                   CHECK (type IN ('2 days before', 'due date')),
    FOREIGN KEY (bill_id) REFERENCES bills(bill_id) ON DELETE CASCADE
);
