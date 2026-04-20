using System.Diagnostics;
using managementsystem.Models;
using managementsystem.Services;
using managementsystem.Views;

namespace managementsystem;

public partial class MainPage : ContentPage
{
    private readonly CollectionRepository _repository = CollectionRepository.Instance;

    public MainPage()
    {
        InitializeComponent();

        CollectionTypePicker.ItemsSource = new List<string>
        {
            "Książki",
            "Gry na konsole",
            "Gry planszowe",
            "Zestawy LEGO",
            "Płyty muzyczne",
            "Inne"
        };

        CollectionsView.ItemsSource = _repository.Collections;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        // tu laduja sie kolekcje przy wejsciu na strone glowna
        await _repository.InitializeAsync();
        CollectionsView.ItemsSource = null;
        CollectionsView.ItemsSource = _repository.Collections;

#if DEBUG
        // info debug: gdzie fizycznie znajduje sie plik danych
        var path = _repository.Storage.DataFilePath;
        DebugPathLabel.Text = $"Ścieżka danych: {path}";
        DebugPathLabel.IsVisible = true;
        Debug.WriteLine($"Ścieżka danych aplikacji: {path}");
#endif
    }

    private async void AddCollection_Clicked(object? sender, EventArgs e)
    {
        // pobranie danych z formularza dodawania kolekcji
        var collectionName = CollectionNameEntry.Text?.Trim() ?? string.Empty;
        var collectionType = CollectionTypePicker.SelectedItem?.ToString() ?? "Inne";

        if (string.IsNullOrWhiteSpace(collectionName))
        {
            await DisplayAlert("Błąd", "Podaj nazwę kolekcji.", "OK");
            return;
        }

        // potwierdzenie przy duplikacie nazwy kolekcji
        if (_repository.Collections.Any(x => string.Equals(x.Name, collectionName, StringComparison.OrdinalIgnoreCase)))
        {
            var shouldAddDuplicate = await DisplayAlert(
                "Duplikat",
                "Kolekcja o tej nazwie już istnieje. Czy chcesz dodać kolejną o tej samej nazwie?",
                "Tak",
                "Nie");

            if (!shouldAddDuplicate)
            {
                return;
            }
        }

        // dodanie nowej kolekcji do listy w pamieci
        _repository.Collections.Add(new CollectionModel
        {
            Name = collectionName,
            Type = collectionType
        });

        // tu zapisuje zmiany do pliku
        await _repository.SaveAsync();

        CollectionNameEntry.Text = string.Empty;
        CollectionTypePicker.SelectedItem = null;
    }

    private async void OpenCollection_Clicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not Guid collectionId)
        {
            return;
        }

        var collection = _repository.Collections.FirstOrDefault(x => x.Id == collectionId);
        if (collection is null)
        {
            return;
        }

        // przejscie do widoku szczegolow wybranej kolekcji
        await Navigation.PushAsync(new CollectionDetailsPage(collection));
    }

    private async void DeleteCollection_Clicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not Guid collectionId)
        {
            return;
        }

        var collection = _repository.Collections.FirstOrDefault(x => x.Id == collectionId);
        if (collection is null)
        {
            return;
        }

        var shouldDelete = await DisplayAlert("Potwierdzenie", $"Usunąć kolekcję '{collection.Name}'?", "Usuń", "Anuluj");
        if (!shouldDelete)
        {
            return;
        }

        // usuniecie kolekcji i utrwalenie zmian w pliku
        _repository.Collections.Remove(collection);
        await _repository.SaveAsync();
    }
}
