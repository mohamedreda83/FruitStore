namespace FruitStore.Models;

public class CartItem
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public decimal? OriginalPrice { get; set; } // if offer applied
    public decimal Quantity { get; set; } // supports fractional weight, e.g. 1.5 kg

    /// <summary>
    /// When the person added this item by typing a money amount ("أدخل المبلغ") rather
    /// than a weight, this holds the EXACT amount they typed — e.g. 100.00 — and it is
    /// never recalculated from Quantity × UnitPrice afterward. Quantity is still derived
    /// (amount ÷ unitPrice) and shown to the person so they know roughly how much they'll
    /// receive, but the money they asked to spend is fixed and authoritative.
    /// Null when the item was added by entering a weight/quantity instead.
    /// </summary>
    public decimal? FixedAmount { get; set; }

    public string? ImagePath { get; set; }
    public string Unit { get; set; } = string.Empty;

    /// <summary>
    /// The line's total price. If the person entered an exact money amount, that amount
    /// is used as-is (never recomputed/rounded away) — otherwise it's Quantity × UnitPrice.
    /// </summary>
    public decimal LineTotal => FixedAmount ?? Math.Round(UnitPrice * Quantity, 2);
}

public class Cart
{
    public List<CartItem> Items { get; set; } = new();
    public decimal Subtotal => Items.Sum(i => i.LineTotal);
    public decimal TotalItems => Items.Sum(i => i.Quantity);
}
