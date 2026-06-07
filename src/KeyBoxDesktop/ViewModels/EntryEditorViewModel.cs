using System.Collections.ObjectModel;
using System.Windows.Input;
using KeyBoxDesktop.Commands;
using KeyBoxDesktop.Models;
using KeyBoxDesktop.Services;

namespace KeyBoxDesktop.ViewModels;

public class EntryEditorViewModel : BaseViewModel
{
    private readonly VaultService _vault;
    private readonly LogService _log;
    private bool _isEditMode;
    private string? _editEntryId;

    // ─── Form Properties ─────────────────────────────────────────────────────

    private string _title = string.Empty;
    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    private string _category = Categories.All[0];
    public string Category
    {
        get => _category;
        set => SetProperty(ref _category, value);
    }

    private string _secretType = SecretTypes.All[0];
    public string SecretType
    {
        get => _secretType;
        set => SetProperty(ref _secretType, value);
    }

    private string _username = string.Empty;
    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    private string _secret = string.Empty;
    public string Secret
    {
        get => _secret;
        set => SetProperty(ref _secret, value);
    }

    private string _urlOrApp = string.Empty;
    public string UrlOrApp
    {
        get => _urlOrApp;
        set => SetProperty(ref _urlOrApp, value);
    }

    private string _notes = string.Empty;
    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }

    private string _tagsText = string.Empty;
    /// <summary>Comma-separated tags input.</summary>
    public string TagsText
    {
        get => _tagsText;
        set => SetProperty(ref _tagsText, value);
    }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    private bool _isError;
    public bool IsError
    {
        get => _isError;
        set => SetProperty(ref _isError, value);
    }

    public bool IsEditMode => _isEditMode;
    public string WindowTitle => _isEditMode ? "Edit Data" : "Tambah Data";

    public ObservableCollection<string> CategoryOptions { get; } = new(Categories.All);
    public ObservableCollection<string> SecretTypeOptions { get; } = new(SecretTypes.All);

    // ─── Commands ────────────────────────────────────────────────────────────

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    // ─── Callbacks ───────────────────────────────────────────────────────────

    public Action? OnSaved;
    public Action? OnCancel;

    public EntryEditorViewModel(VaultService vault, LogService log)
    {
        _vault = vault;
        _log = log;

        SaveCommand = new RelayCommand(DoSave);
        CancelCommand = new RelayCommand(() => OnCancel?.Invoke());
    }

    /// <summary>Initializes the form for a new entry.</summary>
    public void InitNew()
    {
        _isEditMode = false;
        _editEntryId = null;
        ClearForm();
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(WindowTitle));
    }

    /// <summary>Initializes the form for editing an existing entry.</summary>
    public void InitEdit(KeyEntry entry)
    {
        _isEditMode = true;
        _editEntryId = entry.Id;
        Title = entry.Title;
        Category = entry.Category;
        SecretType = entry.SecretType;
        Username = entry.Username;
        Secret = entry.Secret;
        UrlOrApp = entry.UrlOrApp;
        Notes = entry.Notes;
        TagsText = string.Join(", ", entry.Tags);
        StatusMessage = string.Empty;
        IsError = false;
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(WindowTitle));
    }

    private void ClearForm()
    {
        Title = string.Empty;
        Category = Categories.All[0];
        SecretType = SecretTypes.All[0];
        Username = string.Empty;
        Secret = string.Empty;
        UrlOrApp = string.Empty;
        Notes = string.Empty;
        TagsText = string.Empty;
        StatusMessage = string.Empty;
        IsError = false;
    }

    private void DoSave()
    {
        StatusMessage = string.Empty;
        IsError = false;

        if (string.IsNullOrWhiteSpace(Title)) { SetError("Judul tidak boleh kosong."); return; }
        if (string.IsNullOrWhiteSpace(Secret)) { SetError("Secret tidak boleh kosong."); return; }
        if (string.IsNullOrWhiteSpace(Category)) { SetError("Kategori tidak boleh kosong."); return; }
        if (Title.Length > 200) { SetError("Judul terlalu panjang (maks 200 karakter)."); return; }

        var tags = TagsText
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length <= 50)
            .Take(20)
            .ToList();

        try
        {
            if (_isEditMode && _editEntryId is not null)
            {
                var updated = new KeyEntry
                {
                    Id = _editEntryId,
                    Title = Title.Trim(),
                    Category = Category,
                    SecretType = SecretType,
                    Username = Username.Trim(),
                    Secret = Secret,
                    UrlOrApp = UrlOrApp.Trim(),
                    Notes = Notes.Trim(),
                    Tags = tags
                };
                _vault.UpdateEntry(updated);
                _log.Info($"Entry diperbarui: {_editEntryId}");
            }
            else
            {
                var entry = new KeyEntry
                {
                    Title = Title.Trim(),
                    Category = Category,
                    SecretType = SecretType,
                    Username = Username.Trim(),
                    Secret = Secret,
                    UrlOrApp = UrlOrApp.Trim(),
                    Notes = Notes.Trim(),
                    Tags = tags
                };
                _vault.AddEntry(entry);
                _log.Info($"Entry baru ditambahkan: {entry.Id}");
            }

            OnSaved?.Invoke();
        }
        catch (Exception ex)
        {
            _log.Error("Simpan entry gagal", ex);
            SetError($"Gagal menyimpan: {ex.Message}");
        }
    }

    private void SetError(string msg)
    {
        StatusMessage = msg;
        IsError = true;
    }
}
