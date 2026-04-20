namespace managementsystem.Models;

public class CollectionModel
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public List<CustomFieldDefinition> CustomFields { get; set; } = [];

    public List<CollectionItemModel> Items { get; set; } = [];
}
