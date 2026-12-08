using SQLite;

namespace POS.Maui.Data.Entities;

[StoreAsText] public enum UnitType { Kg, Piece, Bundle}
[StoreAsText] public enum DiscountType { None, RoundDown, Haggle}
[StoreAsText] public enum PaymentType { Cash, EWallet, CreditTab}
[StoreAsText] public enum SaleStatus { Completed, Voided}
[StoreAsText] public enum EntryMode { ByQty, ByAmount}
[StoreAsText] public enum LedgerEntryType { Charge, Payment, Adjustment}
[StoreAsText] public enum PaymentMethod { Cash, EWallet}
