namespace FruitStore.Models;

public class CartItem
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public decimal? OriginalPrice { get; set; } // if offer applied
    public int Quantity { get; set; }
    public string? ImagePath { get; set; }
    public string Unit { get; set; } = string.Empty;

    public decimal LineTotal => UnitPrice * Quantity;
}

public class Cart
{
    public List<CartItem> Items { get; set; } = new();
    public decimal Subtotal => Items.Sum(i => i.LineTotal);
    public int TotalItems => Items.Sum(i => i.Quantity);
}
