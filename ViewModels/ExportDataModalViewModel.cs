using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Quell.ViewModels;

public partial class ExportDataModalViewModel : ViewModelBase
{
    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _exportSource = "Specific Database Table";

    public ObservableCollection<string> ExportSources { get; } = new()
    {
        "Specific Database Table",
        "Active Query Results"
    };

    [ObservableProperty]
    private string? _selectedTable;

    public ObservableCollection<string> AvailableTables { get; } = new();

    public bool IsTableSourceSelected => ExportSource == "Specific Database Table";

    [ObservableProperty]
    private string _selectedFormat = "Excel Spreadsheet (*.xlsx)";

    public ObservableCollection<string> ExportFormats { get; } = new()
    {
        "Excel Spreadsheet (*.xlsx)",
        "CSV (Comma Separated Values)",
        "JSON (JavaScript Object Notation)",
        "SQL (INSERT INTO statements)",
        "TSV (Tab Separated Values)",
        "HTML Document (*.html)"
    };

    [ObservableProperty]
    private bool _includeHeaders = true;

    [ObservableProperty]
    private string _delimiter = ",";

    [ObservableProperty]
    private string _filePath = string.Empty;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private bool _hasStatusMessage;

    [ObservableProperty]
    private bool _isSuccess;

    public Func<string, string, bool, string, Task<(bool Success, string Message, int RowCount)>>? PerformExportCallback { get; set; }

    public ExportDataModalViewModel()
    {
        UpdateSuggestedFilePath();
    }

    partial void OnExportSourceChanged(string value)
    {
        OnPropertyChanged(nameof(IsTableSourceSelected));
        UpdateSuggestedFilePath();
    }

    partial void OnSelectedTableChanged(string? value)
    {
        UpdateSuggestedFilePath();
    }

    partial void OnSelectedFormatChanged(string value)
    {
        UpdateSuggestedFilePath();
    }

    public void UpdateSuggestedFilePath()
    {
        string targetDir = !string.IsNullOrWhiteSpace(FilePath)
            ? Path.GetDirectoryName(FilePath) ?? string.Empty
            : string.Empty;

        if (string.IsNullOrWhiteSpace(targetDir))
        {
            targetDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(targetDir))
            {
                targetDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
        }

        string baseName = "export_results";
        if (IsTableSourceSelected && !string.IsNullOrWhiteSpace(SelectedTable))
        {
            baseName = SelectedTable.Replace(".", "_").Replace("[", "").Replace("]", "").Replace("\"", "");
        }

        string ext = GetSelectedExtension();
        FilePath = Path.Combine(targetDir, $"{baseName}.{ext}");
    }

    private string GetSelectedExtension()
    {
        if (SelectedFormat.Contains("CSV", StringComparison.OrdinalIgnoreCase)) return "csv";
        if (SelectedFormat.Contains("JSON", StringComparison.OrdinalIgnoreCase)) return "json";
        if (SelectedFormat.Contains("SQL", StringComparison.OrdinalIgnoreCase)) return "sql";
        if (SelectedFormat.Contains("TSV", StringComparison.OrdinalIgnoreCase)) return "tsv";
        if (SelectedFormat.Contains("HTML", StringComparison.OrdinalIgnoreCase)) return "html";
        return "xlsx";
    }

    public void SetAvailableTables(IEnumerable<string> tables, string? defaultSelected = null)
    {
        AvailableTables.Clear();
        foreach (var t in tables)
        {
            AvailableTables.Add(t);
        }

        if (!string.IsNullOrWhiteSpace(defaultSelected) && AvailableTables.Contains(defaultSelected))
        {
            SelectedTable = defaultSelected;
        }
        else if (AvailableTables.Count > 0)
        {
            SelectedTable = AvailableTables[0];
        }

        UpdateSuggestedFilePath();
    }

    [RelayCommand]
    public void Open()
    {
        StatusMessage = null;
        HasStatusMessage = false;
        UpdateSuggestedFilePath();
        IsOpen = true;
    }

    [RelayCommand]
    public void Close()
    {
        IsOpen = false;
    }

    [RelayCommand]
    public async Task ExportAsync()
    {
        StatusMessage = "Exporting data...";
        HasStatusMessage = true;

        string targetPath = FilePath.Trim();
        string ext = GetSelectedExtension();
        if (!string.IsNullOrWhiteSpace(targetPath) && !Path.HasExtension(targetPath))
        {
            targetPath = $"{targetPath}.{ext}";
            FilePath = targetPath;
        }

        if (PerformExportCallback != null)
        {
            var res = await PerformExportCallback.Invoke(ExportSource, SelectedTable ?? string.Empty, IncludeHeaders, targetPath);
            IsSuccess = res.Success;
            StatusMessage = res.Message;
            if (res.Success)
            {
                await Task.Delay(600);
                IsOpen = false;
            }
        }
        else
        {
            IsOpen = false;
        }
    }

    [RelayCommand]
    public async Task BrowseFile(TopLevel? topLevel)
    {
        if (topLevel?.StorageProvider == null) return;

        string ext = GetSelectedExtension();

        string suggestedName = Path.GetFileNameWithoutExtension(FilePath);
        if (string.IsNullOrEmpty(suggestedName)) suggestedName = "export_results";

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Export File",
            SuggestedFileName = suggestedName,
            DefaultExtension = ext,
            FileTypeChoices = new[]
            {
                new FilePickerFileType(SelectedFormat) { Patterns = new[] { $"*.{ext}" } },
                FilePickerFileTypes.All
            }
        });

        if (file != null)
        {
            FilePath = Services.StorageFileResolver.ResolveWritableFilePath(file, $"{suggestedName}.{ext}");
        }
    }
}
