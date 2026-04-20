namespace managementsystem.Models;

public class CustomFieldDefinition
{
    public string Name { get; set; } = string.Empty;

    public CustomFieldType Type { get; set; } = CustomFieldType.Text;

    public List<string> Options { get; set; } = [];
}
