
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
            PricePerUnitCents INTEGER NOT NULL CHECK (PricePerUnitCents >= 0),
            CostPerUnitCents  INTEGER NULL     CHECK (CostPerUnitCents IS NULL OR CostPerUnitCents >= 0),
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
            PricePerUnitCents INTEGER NOT NULL CHECK (PricePerUnitCents >= 0),
            CostPerUnitCents  INTEGER NULL     CHECK (CostPerUnitCents IS NULL OR CostPerUnitCents >= 0),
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
            OpeningCashCents INTEGER NULL CHECK (OpeningCashCents IS NULL OR OpeningCashCents >= 0),
            CountedCashCents INTEGER NULL CHECK (CountedCashCents IS NULL OR CountedCashCents >= 0)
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
            CalculatedTotalCents INTEGER NOT NULL CHECK (CalculatedTotalCents >= 0),
            DiscountCents        INTEGER NOT NULL DEFAULT 0
                                 CHECK (DiscountCents >= 0 AND DiscountCents <= CalculatedTotalCents),
            DiscountType         TEXT    NOT NULL DEFAULT 'None'
                                 CHECK (DiscountType IN ('None','RoundDown','Haggle')),
            FinalTotalCents      INTEGER NOT NULL,
            PaymentType          TEXT    NOT NULL CHECK (PaymentType IN ('Cash','EWallet','CreditTab')),
            TenderedCents        INTEGER NULL,
            ChangeCents          INTEGER NULL,
            Status               TEXT    NOT NULL DEFAULT 'Completed' CHECK (Status IN ('Completed','Voided')),
            ReceiptPrinted       INTEGER NOT NULL DEFAULT 0 CHECK (ReceiptPrinted IN (0,1)),
            CreatedAt            INTEGER NOT NULL,

            UNIQUE (BusinessDayId, DailyNumber),
            -- the ERD invariant
            CHECK (FinalTotalCents = CalculatedTotalCents - DiscountCents),
            -- discount type and amount must agree
            CHECK ((DiscountCents = 0) = (DiscountType = 'None')),
            -- utang must name a customer
            CHECK (PaymentType <> 'CreditTab' OR CustomerId IS NOT NULL),
            -- tendered/change: cash only, and must add up
            CHECK (
                (PaymentType = 'Cash' AND (
                    (TenderedCents IS NULL AND ChangeCents IS NULL) OR
                    (TenderedCents >= FinalTotalCents AND ChangeCents = TenderedCents - FinalTotalCents)))
                OR (PaymentType <> 'Cash' AND TenderedCents IS NULL AND ChangeCents IS NULL)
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
            UnitPriceSnapshotCents INTEGER NOT NULL CHECK (UnitPriceSnapshotCents >= 0),
            UnitCostSnapshotCents  INTEGER NULL     CHECK (UnitCostSnapshotCents IS NULL OR UnitCostSnapshotCents >= 0),
            QuantityMilli          INTEGER NOT NULL CHECK (QuantityMilli > 0),
            EntryMode              TEXT    NOT NULL DEFAULT 'ByQty' CHECK (EntryMode IN ('ByQty','ByAmount')),
            RequestedAmountCents   INTEGER NULL,
            LineTotalCents         INTEGER NOT NULL CHECK (LineTotalCents >= 0),

            -- reverse-weight: amount present iff ByAmount, and the line equals it exactly
            CHECK ((EntryMode = 'ByAmount') = (RequestedAmountCents IS NOT NULL)),
            CHECK (EntryMode <> 'ByAmount' OR LineTotalCents = RequestedAmountCents)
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
            AmountCents   INTEGER NOT NULL CHECK (AmountCents <> 0),
            PaymentMethod TEXT    NULL     CHECK (PaymentMethod IS NULL OR PaymentMethod IN ('Cash','EWallet')),
            Note          TEXT    NULL,
            CreatedAt     INTEGER NOT NULL,

            CHECK (Type <> 'Charge'  OR (AmountCents > 0 AND SaleId IS NOT NULL AND PaymentMethod IS NULL)),
            CHECK (Type <> 'Payment' OR (AmountCents < 0 AND PaymentMethod IS NOT NULL))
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
               COALESCE(SUM(l.AmountCents), 0) AS BalanceCents,
               MAX(l.CreatedAt)                AS LastActivityAt
        FROM Customer c
        LEFT JOIN LedgerEntry l ON l.CustomerId = c.Id
        GROUP BY c.Id
        """
    ];
}
