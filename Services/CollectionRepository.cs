using System.Collections.ObjectModel;
using managementsystem.Models;

namespace managementsystem.Services;

public class CollectionRepository
{
    private readonly TextDataStorage _storage = new();
    private bool _isInitialized;

    // wspolna instancja repozytorium dla calej aplikacji
    public static CollectionRepository Instance { get; } = new();

    public ObservableCollection<CollectionModel> Collections { get; } = [];

    public TextDataStorage Storage => _storage;

    public async Task InitializeAsync()
    {
        // blokada wielokrotnego ladowania danych przy kolejnych wejsciach w widok
        if (_isInitialized)
        {
            return;
        }

        // tu wczytuja sie wszystkie kolekcje z txt
        var loadedCollections = await _storage.LoadCollectionsAsync();
        Collections.Clear();

        foreach (var collection in loadedCollections)
        {
            Collections.Add(collection);
        }

        _isInitialized = true;
    }

    public Task SaveAsync()
    {
        // tu zapisuje aktualny stan kolekcji do pliku
        return _storage.SaveCollectionsAsync(Collections);
    }
}
