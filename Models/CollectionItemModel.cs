namespace managementsystem.Models;

public class CollectionItemModel
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public string Status { get; set; } = "Nowy";

    public int Rating { get; set; } = 5;

    public string Comment { get; set; } = string.Empty;

    public string ImagePath { get; set; } = string.Empty;

    public Dictionary<string, string> CustomValues { get; set; } = [];

    public bool IsSold => string.Equals(Status, "Sprzedany", StringComparison.OrdinalIgnoreCase);

    public string CustomSummary => string.Join(" • ", CustomValues
        .Where(x => !string.IsNullOrWhiteSpace(x.Value))
        .Select(x => $"{x.Key}: {x.Value}"));
}
