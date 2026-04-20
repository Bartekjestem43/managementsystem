using System.Globalization;
using System.Text;
using managementsystem.Models;

namespace managementsystem.Services;

public class TextDataStorage
{
    private const string FileName = "collections-data.txt";

    public string DataFilePath => Path.Combine(FileSystem.AppDataDirectory, FileName);

    public string ImagesDirectoryPath => Path.Combine(FileSystem.AppDataDirectory, "images");

    public async Task<List<CollectionModel>> LoadCollectionsAsync()
    {
        // gdy plik jeszcze nie istnieje startujemy z pusta lista
        if (!File.Exists(DataFilePath))
        {
            return [];
        }

        // tu odczytuje surowe linie z pliku tekstowego
        var lines = await File.ReadAllLinesAsync(DataFilePath);
        var collections = new List<CollectionModel>();

        CollectionModel? currentCollection = null;
        CollectionItemModel? currentItem = null;

        foreach (var rawLine in lines)
        {
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }

            // rozbicie linii na pola z uwzglednieniem znakow specjalnych
            var parts = SplitEscaped(rawLine, '|');
            if (parts.Count == 0)
            {
                continue;
            }

            var recordType = parts[0];

            switch (recordType)
            {
                // start definicji nowej kolekcj
                case "COLLECTION" when parts.Count >= 4:
                    currentCollection = new CollectionModel
                    {
                        Id = ParseGuid(parts[1]),
                        Name = Unescape(parts[2]),
                        Type = Unescape(parts[3])
                    };
                    collections.Add(currentCollection);
                    currentItem = null;
                    break;

                // definicja dodatkowej kolumny uzytkownika
                case "FIELD" when currentCollection is not null && parts.Count >= 4:
                    currentCollection.CustomFields.Add(new CustomFieldDefinition
                    {
                        Name = Unescape(parts[1]),
                        Type = ParseFieldType(parts[2]),
                        Options = SplitEscaped(parts[3], '~').Select(Unescape).Where(x => !string.IsNullOrWhiteSpace(x)).ToList()
                    });
                    break;

                // start elementu kolekcji
                case "ITEM" when currentCollection is not null && parts.Count >= 8:
                    currentItem = new CollectionItemModel
                    {
                        Id = ParseGuid(parts[1]),
                        Name = Unescape(parts[2]),
                        Price = ParseDecimal(parts[3]),
                        Status = Unescape(parts[4]),
                        Rating = ParseInt(parts[5], 5),
                        Comment = Unescape(parts[6]),
                        ImagePath = Unescape(parts[7])
                    };
                    currentCollection.Items.Add(currentItem);
                    break;

                // wartosc dla dynamicznej kolumny elementu
                case "VALUE" when currentItem is not null && parts.Count >= 3:
                    currentItem.CustomValues[Unescape(parts[1])] = Unescape(parts[2]);
                    break;

                case "ENDITEM":
                    currentItem = null;
                    break;

                case "ENDCOLLECTION":
                    currentCollection = null;
                    currentItem = null;
                    break;
            }
        }

        return collections;
    }

    public async Task SaveCollectionsAsync(IEnumerable<CollectionModel> collections)
    {
        // tu buduje wszystkie linie do zapisu we wlasnym formacie txt
        var lines = new List<string>();

        foreach (var collection in collections)
        {
            lines.Add(string.Join("|", "COLLECTION", collection.Id, Escape(collection.Name), Escape(collection.Type)));

            foreach (var field in collection.CustomFields)
            {
                var options = string.Join("~", field.Options.Select(Escape));
                lines.Add(string.Join("|", "FIELD", Escape(field.Name), (int)field.Type, options));
            }

            foreach (var item in collection.Items)
            {
                lines.Add(string.Join("|",
                    "ITEM",
                    item.Id,
                    Escape(item.Name),
                    item.Price.ToString(CultureInfo.InvariantCulture),
                    Escape(item.Status),
                    item.Rating,
                    Escape(item.Comment),
                    Escape(item.ImagePath)));

                foreach (var customValue in item.CustomValues)
                {
                    lines.Add(string.Join("|", "VALUE", Escape(customValue.Key), Escape(customValue.Value)));
                }

                lines.Add("ENDITEM");
            }

            lines.Add("ENDCOLLECTION");
        }

        // tu zapisuje caly plik danych aplikacji
        await File.WriteAllLinesAsync(DataFilePath, lines, Encoding.UTF8);
    }

    public async Task<string> CopyImageToStorageAsync(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            return string.Empty;
        }

        // tworze katalog na obrazy jesli jeszcze nie istnieje
        Directory.CreateDirectory(ImagesDirectoryPath);

        var extension = Path.GetExtension(sourcePath);
        var destinationPath = Path.Combine(ImagesDirectoryPath, $"{Guid.NewGuid()}{extension}");

        // kopiuje wybrane zdjecie do folderu aplikacji
        await using var sourceStream = File.OpenRead(sourcePath);
        await using var destinationStream = File.Create(destinationPath);
        await sourceStream.CopyToAsync(destinationStream);

        return destinationPath;
    }

    private static Guid ParseGuid(string value)
    {
        return Guid.TryParse(value, out var guid) ? guid : Guid.NewGuid();
    }

    private static decimal ParseDecimal(string value)
    {
        return decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var number) ? number : 0m;
    }

    private static int ParseInt(string value, int fallback)
    {
        return int.TryParse(value, out var number) ? number : fallback;
    }

    private static CustomFieldType ParseFieldType(string value)
    {
        if (int.TryParse(value, out var enumValue) && Enum.IsDefined(typeof(CustomFieldType), enumValue))
        {
            return (CustomFieldType)enumValue;
        }

        return CustomFieldType.Text;
    }

    private static string Escape(string value)
    {
        // uciekanie separatorow i znakow nowej linii przed zapisem
        return value
            .Replace("\\", "\\\\")
            .Replace("|", "\\|")
            .Replace("~", "\\~")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r");
    }

    private static string Unescape(string value)
    {
        // przywracanie oryginalnych znakow po odczycie z pliku
        var builder = new StringBuilder();
        var escaping = false;

        foreach (var character in value)
        {
            if (escaping)
            {
                builder.Append(character switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    _ => character
                });
                escaping = false;
                continue;
            }

            if (character == '\\')
            {
                escaping = true;
                continue;
            }

            builder.Append(character);
        }

        if (escaping)
        {
            builder.Append('\\');
        }

        return builder.ToString();
    }

    private static List<string> SplitEscaped(string input, char separator)
    {
        // dzielenie po separatorze tylko tam gdzie nie jest on escaped
        var result = new List<string>();
        var current = new StringBuilder();
        var escaping = false;

        foreach (var character in input)
        {
            if (escaping)
            {
                current.Append('\\');
                current.Append(character);
                escaping = false;
                continue;
            }

            if (character == '\\')
            {
                escaping = true;
                continue;
            }

            if (character == separator)
            {
                result.Add(current.ToString());
                current.Clear();
                continue;
            }

            current.Append(character);
        }

        if (escaping)
        {
            current.Append('\\');
        }

        result.Add(current.ToString());
        return result;
    }
}
