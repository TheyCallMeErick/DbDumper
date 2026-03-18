namespace DbDumper.TUI.Models;

public enum MainMenuAction
{
    NewQuery,
    SavedConnections,
    History,
    About,
    Exit
}

public enum ConnectionSource
{
    SavedConnection,
    AdHoc
}

public enum PostQueryAction
{
    ExportHtml,
    NewQuery,
    BackToMenu
}
