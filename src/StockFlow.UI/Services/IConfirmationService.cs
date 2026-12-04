namespace StockFlow.UI.Services;

public interface IConfirmationService
{
    bool Confirm(string message);
}

public interface IReportFileDialog
{
    string? ShowCsvSaveDialog(string fileName);
}
