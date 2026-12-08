
namespace POS.Maui.Data.Schema;

internal static class V1_Initial
{
    public static readonly string[] Statements =
    [
        // ───────── Produce ─────────
        """
        CREATE TABLE Produce (
            Id                TEXT    PRIMARY KEY NOT NULL,
            Name              TEXT    NOT NULL COLLATE NOCASE CHECK (length(trim(Name)) > 0),
            UnitType          TEXT    NOT NULL CHECK (UnitType IN ('Kg','Piece','Bundle')),
            PricePerUnitPesos INTEGER NOT NULL CHECK (PricePerUnitPesos >= 0),
            CostPerUnitPesos  INTEGER NULL     CHECK (CostPerUnitPesos IS NULL OR CostPerUnitPesos >= 0),
            ColorHex          TEXT    NOT NULL DEFAULT '#9E9E9E',
            ImagePath         TEXT    NULL,
            SortOrder         INTEGER NOT NULL DEFAULT 0,
            IsAvailable       INTEGER NOT NULL DEFAULT 1 CHECK (IsAvailable IN (0,1)),
            IsArchived        INTEGER NOT NULL DEFAULT 0 CHECK (IsArchived IN (0,1)),
            UpdatedAt         INTEGER NOT NULL
        )
        """,
        // No two ACTIVE items with the same name (archived duplicates allowed)
        "CREATE UNIQUE INDEX UX_Produce_Name_Active ON Produce(Name) WHERE IsArchived = 0",
        "CREATE INDEX IX_Produce_Grid ON Produce(IsArchived, SortOrder)",

        // ───────── PriceLog ─────────
        """
        CREATE TABLE PriceLog (
            Id                TEXT    PRIMARY KEY NOT NULL,
            ProduceId         TEXT    NOT NULL REFERENCES Produce(Id) ON DELETE RESTRICT,
            PricePerUnitPesos INTEGER NOT NULL CHECK (PricePerUnitPesos >= 0),
            CostPerUnitPesos  INTEGER NULL     CHECK (CostPerUnitPesos IS NULL OR CostPerUnitPesos >= 0),
            ChangedAt         INTEGER NOT NULL
        )
        """,
        "CREATE INDEX IX_PriceLog_Produce_ChangedAt ON PriceLog(ProduceId, ChangedAt DESC)",

        // ───────── BusinessDay ─────────
        """
        CREATE TABLE BusinessDay (
            Id               TEXT    PRIMARY KEY NOT NULL,
            LocalDate        TEXT    NOT NULL UNIQUE
                             CHECK (LocalDate GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]'),
            OpenedAt         INTEGER NOT NULL,
            ClosedAt         INTEGER NULL CHECK (ClosedAt IS NULL OR ClosedAt >= OpenedAt),
            OpeningCashPesos INTEGER NULL CHECK (OpeningCashPesos IS NULL OR OpeningCashPesos >= 0),
            CountedCashPesos INTEGER NULL CHECK (CountedCashPesos IS NULL OR CountedCashPesos >= 0)
        )
        """,

        // ───────── Customer ─────────
        """
        CREATE TABLE Customer (
            Id        TEXT    PRIMARY KEY NOT NULL,
            Name      TEXT    NOT NULL COLLATE NOCASE CHECK (length(trim(Name)) > 0),
            Phone     TEXT    NULL,
            Note      TEXT    NULL,
            CreatedAt INTEGER NOT NULL
        )
        """,
        "CREATE UNIQUE INDEX UX_Customer_Phone ON Customer(Phone) WHERE Phone IS NOT NULL",
        "CREATE INDEX IX_Customer_Name ON Customer(Name)",

        // ───────── Sale ─────────
        """
        CREATE TABLE Sale (
            Id                   TEXT    PRIMARY KEY NOT NULL,
            BusinessDayId        TEXT    NOT NULL REFERENCES BusinessDay(Id) ON DELETE RESTRICT,
            DailyNumber          INTEGER NOT NULL CHECK (DailyNumber > 0),
            CustomerId           TEXT    NULL     REFERENCES Customer(Id)    ON DELETE RESTRICT,
            CalculatedTotalPesos INTEGER NOT NULL CHECK (CalculatedTotalPesos >= 0),
            DiscountPesos        INTEGER NOT NULL DEFAULT 0
                                 CHECK (DiscountPesos >= 0 AND DiscountPesos <= CalculatedTotalPesos),
            DiscountType         TEXT    NOT NULL DEFAULT 'None'
                                 CHECK (DiscountType IN ('None','RoundDown','Haggle')),
            FinalTotalPesos      INTEGER NOT NULL,
            PaymentType          TEXT    NOT NULL CHECK (PaymentType IN ('Cash','EWallet','CreditTab')),
            TenderedPesos        INTEGER NULL,
            ChangePesos          INTEGER NULL,
            Status               TEXT    NOT NULL DEFAULT 'Completed' CHECK (Status IN ('Completed','Voided')),
            ReceiptPrinted       INTEGER NOT NULL DEFAULT 0 CHECK (ReceiptPrinted IN (0,1)),
            CreatedAt            INTEGER NOT NULL,

            UNIQUE (BusinessDayId, DailyNumber),
            -- the ERD invariant
            CHECK (FinalTotalPesos = CalculatedTotalPesos - DiscountPesos),
            -- discount type and amount must agree
            CHECK ((DiscountPesos = 0) = (DiscountType = 'None')),
            -- utang must name a customer
            CHECK (PaymentType <> 'CreditTab' OR CustomerId IS NOT NULL),
            -- tendered/change: cash only, and must add up
            CHECK (
                (PaymentType = 'Cash' AND (
                    (TenderedPesos IS NULL AND ChangePesos IS NULL) OR
                    (TenderedPesos >= FinalTotalPesos AND ChangePesos = TenderedPesos - FinalTotalPesos)))
                OR (PaymentType <> 'Cash' AND TenderedPesos IS NULL AND ChangePesos IS NULL)
            )
        )
        """,
        "CREATE INDEX IX_Sale_Day_Status ON Sale(BusinessDayId, Status)",
        "CREATE INDEX IX_Sale_Customer ON Sale(CustomerId) WHERE CustomerId IS NOT NULL",

        // ───────── SaleItem ─────────
        """
        CREATE TABLE SaleItem (
            Id                     TEXT    PRIMARY KEY NOT NULL,
            SaleId                 TEXT    NOT NULL REFERENCES Sale(Id)    ON DELETE RESTRICT,
            ProduceId              TEXT    NOT NULL REFERENCES Produce(Id) ON DELETE RESTRICT,
            NameSnapshot           TEXT    NOT NULL,
            UnitTypeSnapshot       TEXT    NOT NULL CHECK (UnitTypeSnapshot IN ('Kg','Piece','Bundle')),
            UnitPriceSnapshotPesos INTEGER NOT NULL CHECK (UnitPriceSnapshotPesos >= 0),
            UnitCostSnapshotPesos  INTEGER NULL     CHECK (UnitCostSnapshotPesos IS NULL OR UnitCostSnapshotPesos >= 0),
            QuantityMilli          INTEGER NOT NULL CHECK (QuantityMilli > 0),
            EntryMode              TEXT    NOT NULL DEFAULT 'ByQty' CHECK (EntryMode IN ('ByQty','ByAmount')),
            RequestedAmountPesos   INTEGER NULL,
            LineTotalPesos         INTEGER NOT NULL CHECK (LineTotalPesos >= 0),

            -- reverse-weight: amount present iff ByAmount, and the line equals it exactly
            CHECK ((EntryMode = 'ByAmount') = (RequestedAmountPesos IS NOT NULL)),
            CHECK (EntryMode <> 'ByAmount' OR LineTotalPesos = RequestedAmountPesos)
        )
        """,
        "CREATE INDEX IX_SaleItem_Sale ON SaleItem(SaleId)",
        "CREATE INDEX IX_SaleItem_Produce ON SaleItem(ProduceId)",

        // ───────── LedgerEntry ─────────
        """
        CREATE TABLE LedgerEntry (
            Id            TEXT    PRIMARY KEY NOT NULL,
            CustomerId    TEXT    NOT NULL REFERENCES Customer(Id)    ON DELETE RESTRICT,
            BusinessDayId TEXT    NOT NULL REFERENCES BusinessDay(Id) ON DELETE RESTRICT,
            SaleId        TEXT    NULL     REFERENCES Sale(Id)        ON DELETE RESTRICT,
            Type          TEXT    NOT NULL CHECK (Type IN ('Charge','Payment','Adjustment')),
            AmountPesos   INTEGER NOT NULL CHECK (AmountPesos <> 0),
            PaymentMethod TEXT    NULL     CHECK (PaymentMethod IS NULL OR PaymentMethod IN ('Cash','EWallet')),
            Note          TEXT    NULL,
            CreatedAt     INTEGER NOT NULL,

            CHECK (Type <> 'Charge'  OR (AmountPesos > 0 AND SaleId IS NOT NULL AND PaymentMethod IS NULL)),
            CHECK (Type <> 'Payment' OR (AmountPesos < 0 AND PaymentMethod IS NOT NULL))
        )
        """,
        "CREATE INDEX IX_Ledger_Customer ON LedgerEntry(CustomerId, CreatedAt)",
        "CREATE INDEX IX_Ledger_Day_Type ON LedgerEntry(BusinessDayId, Type)",
        // a sale can be charged to a tab only once
        "CREATE UNIQUE INDEX UX_Ledger_SaleCharge ON LedgerEntry(SaleId) WHERE Type = 'Charge'",

        // ───────── Views ─────────
        """
        CREATE VIEW CustomerBalance AS
        SELECT c.Id AS CustomerId, c.Name, c.Phone,
               COALESCE(SUM(l.AmountPesos), 0) AS BalancePesos,
               MAX(l.CreatedAt)                AS LastActivityAt
        FROM Customer c
        LEFT JOIN LedgerEntry l ON l.CustomerId = c.Id
        GROUP BY c.Id
        """
    ];
}
