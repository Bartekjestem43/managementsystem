using System.Collections.ObjectModel;
using managementsystem.Models;
using managementsystem.Services;

namespace managementsystem.Views;

public partial class CollectionDetailsPage : ContentPage
{
    private readonly CollectionRepository _repository = CollectionRepository.Instance;
    private readonly CollectionModel _collection;
    private readonly ObservableCollection<CollectionItemModel> _displayItems = [];
    private readonly Dictionary<string, View> _customInputs = [];

    private Guid? _editingItemId;
    private string _currentImagePath = string.Empty;

    public CollectionDetailsPage(CollectionModel collection)
    {
        InitializeComponent();

        // aktualnie otwarta kolekcja
        _collection = collection;

        ItemStatusPicker.ItemsSource = new List<string>
        {
            "Nowy",
            "U¿yty",
            "Na sprzeda¿",
            "Sprzedany",
            "Chcê kupiæ"
        };

        CustomColumnTypePicker.ItemsSource = Enum.GetValues(typeof(CustomFieldType)).Cast<CustomFieldType>().ToList();

        ItemsCollectionView.ItemsSource = _displayItems;

        CollectionTitleLabel.Text = _collection.Name;
        CollectionTypeLabel.Text = $"Typ: {_collection.Type}";

        RefreshCustomColumnsPreview();
        BuildCustomInputs();
        // odswiezenie listy elementow po otwarciu widoku
        RefreshItems();
    }

    private void RefreshItems()
    {
        _displayItems.Clear();

        // sprzedane elementy laduja sie na koncu listy
        foreach (var item in _collection.Items
                     .OrderBy(x => x.IsSold)
                     .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            _displayItems.Add(item);
        }
    }

    private void BuildCustomInputs(Dictionary<string, string>? values = null)
    {
        // budowanie dynamicznych pol formularza na podstawie kolumn uzytkownika
        _customInputs.Clear();
        CustomFieldInputsLayout.Children.Clear();

        if (_collection.CustomFields.Count == 0)
        {
            return;
        }

        CustomFieldInputsLayout.Children.Add(new Label
        {
            Text = "Dodatkowe pola u¿ytkownika",
            FontAttributes = FontAttributes.Bold,
            TextColor = Color.FromArgb("#236437")
        });

        foreach (var field in _collection.CustomFields)
        {
            CustomFieldInputsLayout.Children.Add(new Label { Text = field.Name });

            View input;

            if (field.Type == CustomFieldType.Choice)
            {
                var picker = new Picker
                {
                    ItemsSource = field.Options,
                    Title = $"Wybierz: {field.Name}"
                };

                if (values is not null && values.TryGetValue(field.Name, out var selectedValue))
                {
                    picker.SelectedItem = field.Options.FirstOrDefault(x => string.Equals(x, selectedValue, StringComparison.OrdinalIgnoreCase));
                }

                input = picker;
            }
            else
            {
                var entry = new Entry
                {
                    Placeholder = field.Type == CustomFieldType.Number ? "Wartoœæ liczbowa" : "Wartoœæ tekstowa",
                    Keyboard = field.Type == CustomFieldType.Number ? Keyboard.Numeric : Keyboard.Default,
                    Text = values is not null && values.TryGetValue(field.Name, out var value) ? value : string.Empty
                };

                input = entry;
            }

            _customInputs[field.Name] = input;
            CustomFieldInputsLayout.Children.Add(input);
        }
    }

    private Dictionary<string, string> ReadCustomValues()
    {
        // odczyt wartosci z dynamicznych pol formularza
        var values = new Dictionary<string, string>();

        foreach (var field in _collection.CustomFields)
        {
            if (!_customInputs.TryGetValue(field.Name, out var input))
            {
                continue;
            }

            var value = input switch
            {
                Entry entry => entry.Text?.Trim() ?? string.Empty,
                Picker picker => picker.SelectedItem?.ToString() ?? string.Empty,
                _ => string.Empty
            };

            if (!string.IsNullOrWhiteSpace(value))
            {
                values[field.Name] = value;
            }
        }

        return values;
    }

    private async void AddCustomColumn_Clicked(object? sender, EventArgs e)
    {
        // dodawanie nowej kolumny txt/num/choise dla tej kolekcji
        var fieldName = CustomColumnNameEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(fieldName))
        {
            await DisplayAlert("B³¹d", "Podaj nazwê kolumny.", "OK");
            return;
        }

        if (_collection.CustomFields.Any(x => string.Equals(x.Name, fieldName, StringComparison.OrdinalIgnoreCase)))
        {
            await DisplayAlert("B³¹d", "Kolumna o tej nazwie ju¿ istnieje.", "OK");
            return;
        }

        var selectedType = CustomColumnTypePicker.SelectedItem as CustomFieldType? ?? CustomFieldType.Text;

        var newField = new CustomFieldDefinition
        {
            Name = fieldName,
            Type = selectedType,
            Options = selectedType == CustomFieldType.Choice
                ? (CustomColumnOptionsEntry.Text ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList()
                : []
        };

        if (newField.Type == CustomFieldType.Choice && newField.Options.Count == 0)
        {
            await DisplayAlert("B³¹d", "Dla typu Choice podaj opcje oddzielone przecinkami.", "OK");
            return;
        }

        _collection.CustomFields.Add(newField);
        BuildCustomInputs();
        RefreshCustomColumnsPreview();
        // zapis nowej konfiguracji kolumn do pliku
        await _repository.SaveAsync();

        CustomColumnNameEntry.Text = string.Empty;
        CustomColumnTypePicker.SelectedItem = null;
        CustomColumnOptionsEntry.Text = string.Empty;
    }

    private async void SaveItem_Clicked(object? sender, EventArgs e)
    {
        // pobranie danych wpisanych w formularzu elementu
        var itemName = ItemNameEntry.Text?.Trim() ?? string.Empty;
        var status = ItemStatusPicker.SelectedItem?.ToString() ?? "Nowy";
        var comment = ItemCommentEditor.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(itemName))
        {
            await DisplayAlert("B³¹d", "Podaj nazwê elementu.", "OK");
            return;
        }

        if (!decimal.TryParse(ItemPriceEntry.Text, out var price))
        {
            price = 0;
        }

        if (!int.TryParse(ItemRatingEntry.Text, out var rating))
        {
            rating = 5;
        }

        rating = Math.Clamp(rating, 1, 10);

        var duplicateExists = _collection.Items.Any(x =>
            x.Id != _editingItemId &&
            string.Equals(x.Name, itemName, StringComparison.OrdinalIgnoreCase));

        // potwierdzenie przy probie zapisania duplikatu elementu
        if (duplicateExists)
        {
            var shouldContinue = await DisplayAlert(
                "Duplikat",
                "Element o tej nazwie ju¿ istnieje. Czy mimo to zapisaæ?",
                "Tak",
                "Nie");

            if (!shouldContinue)
            {
                return;
            }
        }

        if (_editingItemId is null)
        {
            // dodanie nowego elementu
            var newItem = new CollectionItemModel
            {
                Name = itemName,
                Price = price,
                Status = status,
                Rating = rating,
                Comment = comment,
                ImagePath = _currentImagePath,
                CustomValues = ReadCustomValues()
            };

            _collection.Items.Add(newItem);
        }
        else
        {
            // edycja juz istniejacego elementu
            var item = _collection.Items.FirstOrDefault(x => x.Id == _editingItemId.Value);
            if (item is null)
            {
                return;
            }

            item.Name = itemName;
            item.Price = price;
            item.Status = status;
            item.Rating = rating;
            item.Comment = comment;
            item.ImagePath = _currentImagePath;
            item.CustomValues = ReadCustomValues();
        }

        // tu zapisuje wszystkie zmiany elementu do pliku
        await _repository.SaveAsync();

        RefreshItems();
        ClearForm();
    }

    private void ClearForm_Clicked(object? sender, EventArgs e)
    {
        ClearForm();
    }

    private async void PickImage_Clicked(object? sender, EventArgs e)
    {
        try
        {
            // wybor zdjecia z urzadzenia
            var fileResult = await MediaPicker.Default.PickPhotoAsync();
            if (fileResult is null)
            {
                return;
            }

            // kopia obrazka do katalogu aplikacji i podpiecie pod element
            var copiedPath = await _repository.Storage.CopyImageToStorageAsync(fileResult.FullPath);
            _currentImagePath = copiedPath;
            ItemImagePreview.Source = string.IsNullOrWhiteSpace(copiedPath) ? null : ImageSource.FromFile(copiedPath);
        }
        catch
        {
            await DisplayAlert("B³¹d", "Nie uda³o siê wybraæ grafiki.", "OK");
        }
    }

    private void EditItem_Clicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not Guid itemId)
        {
            return;
        }

        var item = _collection.Items.FirstOrDefault(x => x.Id == itemId);
        if (item is null)
        {
            return;
        }

        // zaladowanie danych wybranego elementu do formularza edycji
        _editingItemId = item.Id;

        EditModeLabel.Text = $"Edycja: {item.Name}";
        ItemNameEntry.Text = item.Name;
        ItemPriceEntry.Text = item.Price.ToString();
        ItemStatusPicker.SelectedItem = item.Status;
        ItemRatingEntry.Text = item.Rating.ToString();
        ItemCommentEditor.Text = item.Comment;

        _currentImagePath = item.ImagePath;
        ItemImagePreview.Source = string.IsNullOrWhiteSpace(item.ImagePath) ? null : ImageSource.FromFile(item.ImagePath);

        BuildCustomInputs(item.CustomValues);
    }

    private async void DeleteItem_Clicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not Guid itemId)
        {
            return;
        }

        var item = _collection.Items.FirstOrDefault(x => x.Id == itemId);
        if (item is null)
        {
            return;
        }

        var shouldDelete = await DisplayAlert("Potwierdzenie", $"Usun¹æ element '{item.Name}'?", "Usuñ", "Anuluj");
        if (!shouldDelete)
        {
            return;
        }

        // usuniecie elementu i zapis nowego stanu kolekcji
        _collection.Items.Remove(item);
        await _repository.SaveAsync();

        if (_editingItemId == itemId)
        {
            ClearForm();
        }

        RefreshItems();
    }

    private void RefreshCustomColumnsPreview()
    {
        CustomColumnsPreviewLabel.Text = _collection.CustomFields.Count == 0
            ? "Brak w³asnych kolumn."
            : $"Kolumny: {string.Join(", ", _collection.CustomFields.Select(x => x.Name))}";
    }

    private void ClearForm()
    {
        // przywrocenie formularza do trybu dodawania nowego elementu
        _editingItemId = null;
        _currentImagePath = string.Empty;

        EditModeLabel.Text = "Nowy element";
        ItemNameEntry.Text = string.Empty;
        ItemPriceEntry.Text = string.Empty;
        ItemStatusPicker.SelectedIndex = -1;
        ItemRatingEntry.Text = "5";
        ItemCommentEditor.Text = string.Empty;
        ItemImagePreview.Source = null;

        BuildCustomInputs();
    }
}
