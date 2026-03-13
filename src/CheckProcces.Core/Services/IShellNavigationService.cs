namespace CheckProcces.Core.Services;

public interface IShellNavigationService
{
    void OpenContainingFolder(string path);

    void ShowInExplorer(string path);
}
