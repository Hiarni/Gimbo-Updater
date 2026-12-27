using System.Net.Http;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Util;

namespace GimboUpdater.App.ViewModels;

/// <summary>Ein weiterer Download (Android-App, Erweiterung): Version zeigen und die Datei in „Downloads“ speichern.</summary>
public sealed partial class ExtraItem : ObservableObject
{
    public ExtraItem(MainViewModel owner, HttpClient http, ExtraInfo info)
    {
        Info = info;
        Icon = AppItem.LoadIcon(info.Icon);
        Save = new SaveJob(http, info.Owner, info.Repo, () => Release?.Asset, owner.SaveFinished);
    }

    public ExtraInfo Info { get; }
    public ImageSource? Icon { get; }
    public SaveJob Save { get; }
    public string Name => Info.Name;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(VersionText), nameof(CanSave), nameof(Tip))]
    private ExtraRelease? _release;

    public string VersionText => Release?.VersionText ?? "";
    public bool CanSave => Release is not null;

    public string Tip => Release is { } r
        ? L.T($"{r.Asset.Name} ({Installer.SizeText(r.Asset.Size)}) in Downloads speichern", $"Save {r.Asset.Name} ({Installer.SizeText(r.Asset.Size)}) to Downloads")
          + (r.Asset.Signed ? L.T(", signiert", ", signed") : L.T(", nicht signiert", ", not signed"))
        : L.T("Noch nicht geprüft", "Not checked yet");

    [RelayCommand]
    private void GitHub() => App.OpenUrl((Release?.PageUrl ?? Info.RepoUrl).ToString());
}
