USE Billevo; -- Billevo database select kar raha hai
GO           -- Pichli batch ko SQL Server par execute karta hai

-- ================================================================
-- TRIGGER 1: trg_SetBillStatus
-- Jab Bills table mein naya bill INSERT ho ya due_date UPDATE ho,
-- to yeh trigger due_date ko aaj ki date se compare karke status
-- automatically set karta hai (jab tak bill 'Paid' na ho):
--   - Overdue   : due_date aaj se guzar chuki hai (< aaj)
--   - Due Today : due_date aaj hi hai (= aaj)
--   - Due Soon  : due_date agle 2 din ke andar hai (<= aaj + 2 din)
--   - Upcoming  : due_date 2 din se zyada door hai (> aaj + 2 din)
-- ================================================================
IF OBJECT_ID('trg_SetBillStatus', 'TR') IS NOT NULL
    DROP TRIGGER trg_SetBillStatus;
GO

CREATE TRIGGER trg_SetBillStatus
ON Bills
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    -- Sirf tab chale jab naya bill INSERT ho ya due_date UPDATE ho
    IF EXISTS (SELECT 1 FROM deleted) AND NOT UPDATE(due_date)
        RETURN;

    UPDATE b
    SET b.status = CASE
        WHEN i.due_date < CAST(GETDATE() AS DATE)
            THEN 'Overdue'
        WHEN i.due_date = CAST(GETDATE() AS DATE)
            THEN 'Due Today'
        WHEN i.due_date <= DATEADD(DAY, 2, CAST(GETDATE() AS DATE))
            THEN 'Due Soon'
        ELSE 'Upcoming'
    END
    FROM Bills b
    INNER JOIN inserted i
        ON b.bill_id = i.bill_id
    WHERE b.status <> 'Paid';
END;
GO

