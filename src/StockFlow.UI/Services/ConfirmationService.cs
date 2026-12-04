using Microsoft.Win32;
using System.Windows;

namespace StockFlow.UI.Services;

public sealed class ConfirmationService : IConfirmationService
{
    public bool Confirm(string message) =>
        MessageBox.Show(message, "StockFlow", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
        == MessageBoxResult.Yes;
}

public sealed class ReportFileDialog : IReportFileDialog
{
    public string? ShowCsvSaveDialog(string fileName)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "CSV файл (*.csv)|*.csv",
            FileName = fileName
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
