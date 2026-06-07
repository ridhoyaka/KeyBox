using System.Collections.ObjectModel;
using System.Windows.Input;
using KeyBoxDesktop.Commands;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Services;

namespace KeyBoxDesktop.ViewModels;

public class DashboardViewModel : BaseViewModel
{
    private readonly VaultService _vault;
    private readonly LogService _log;

    // ─── Properties ──────────────────────────────────────────────────────────

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set { SetProperty(ref _searchText, value); ApplyFilter(); }
    }

    private string _selectedCategory = "Semua";
    public string SelectedCategory
    {
        get => _selectedCategory;
        set { SetProperty(ref _selectedCategory, value); ApplyFilter(); }
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public ObservableCollection<KeyEntry> FilteredEntries { get; } = new();
    public ObservableCollection<string> CategoryFilter { get; } = new();

    // ─── Commands ────────────────────────────────────────────────────────────

    public ICommand AddEntryCommand { get; }
    public ICommand SelectEntryCommand { get; }
    public ICommand LockCommand { get; }
    public ICommand BackupCommand { get; }
    public ICommand SettingsCommand { get; }

    // ─── Callbacks ───────────────────────────────────────────────────────────

    public Action? OnAddEntry;
    public Action<KeyEntry>? OnSelectEntry;
    public Action? OnLock;
    public Action? OnBackup;
    public Action? OnSettings;

    public DashboardViewModel(VaultService vault, LogService log)
    {
        _vault = vault;
        _log = log;

        AddEntryCommand = new RelayCommand(() => OnAddEntry?.Invoke());
        SelectEntryCommand = new RelayCommand(e => OnSelectEntry?.Invoke((KeyEntry)e!), e => e is KeyEntry);
        LockCommand = new RelayCommand(() => OnLock?.Invoke());
        BackupCommand = new RelayCommand(() => OnBackup?.Invoke());
        SettingsCommand = new RelayCommand(() => OnSettings?.Invoke());
    }

    public void Load()
    {
        RebuildCategoryFilter();
        ApplyFilter();
    }

    public void Refresh()
    {
        RebuildCategoryFilter();
        ApplyFilter();
    }

    private void RebuildCategoryFilter()
    {
        CategoryFilter.Clear();
        CategoryFilter.Add("Semua");
        foreach (var cat in Categories.All)
            CategoryFilter.Add(cat);

        // Add any custom categories present in data
        if (_vault.IsUnlocked)
        {
            foreach (var entry in _vault.GetEntries())
            {
                if (!CategoryFilter.Contains(entry.Category))
                    CategoryFilter.Add(entry.Category);
            }
        }
    }

    private void ApplyFilter()
    {
        FilteredEntries.Clear();
        if (!_vault.IsUnlocked) return;

        var entries = _vault.GetEntries();
        string q = _searchText.Trim().ToLowerInvariant();

        foreach (var entry in entries)
        {
            bool matchCategory = SelectedCategory == "Semua" || entry.Category == SelectedCategory;
            bool matchSearch = string.IsNullOrEmpty(q)
                || entry.Title.ToLowerInvariant().Contains(q)
                || entry.Category.ToLowerInvariant().Contains(q)
                || entry.Notes.ToLowerInvariant().Contains(q)
                || entry.Tags.Any(t => t.ToLowerInvariant().Contains(q));

            if (matchCategory && matchSearch)
                FilteredEntries.Add(entry);
        }

        StatusMessage = $"{FilteredEntries.Count} entri ditemukan";
    }
}
