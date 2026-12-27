using GimboUpdater.App.ViewModels;
using GimboUpdater.Core.Apps;
using GimboUpdater.Core.Settings;

namespace GimboUpdater.Core.Tests;

/// <summary>Was mit wartenden und fehlgeschlagenen Updates geschieht, wenn der Benutzer die Regeln ändert (ohne Netz, ohne Installation).</summary>
public sealed class ViewModelTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "gu-test-" + Guid.NewGuid().ToString("N")[..6]);
    private readonly MainViewModel _vm;
    private readonly AppItem _wall;

    public ViewModelTests()
    {
        _ = System.Windows.Application.Current; // meldet pack:// für die App-Symbole an
        _vm = new MainViewModel(new SettingsStore(_dir), new AppSettings { Mode = UpdateMode.Auto }, demo: true);
        _wall = Set("Gimbo-Wall", "3.2.0", "3.3.0");
        _wall.State = ItemState.Waiting;
        _vm.Regroup();
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private AppItem Set(string repo, string installed, string? release)
    {
        var i = _vm.Items.Single(x => x.Repo == repo);
        i.Installed = new Installed(new Version(installed), @"C:\X", @"C:\X\x.exe", false);
        if (release is not null)
            i.Release = new Release(new Version(release), "v" + release, "x.exe", new Uri("https://github.com/x"), 1, new string('0', 64), true, [], new Uri("https://github.com/x"), null);
        i.Settle();
        return i;
    }

    [Theory]
    [InlineData(ItemState.Waiting, false)]
    [InlineData(ItemState.Waiting, true)]
    [InlineData(ItemState.Failed, false)]
    public void SkippedVersionNoLongerWaits(ItemState state, bool userWait)
    {
        _wall.State = state;
        _wall.UserWait = userWait;
        _vm.Regroup();
        Assert.Contains(_wall, _vm.Updates);
        _vm.Skip(_wall);
        Assert.Equal(ItemState.Update, _wall.State);
        Assert.DoesNotContain(_wall, _vm.Updates);
        Assert.Equal(0, _vm.UpdateCount);
    }

    [Fact]
    public void IgnoredAppNoLongerWaits()
    {
        _wall.UserWait = true;
        _vm.SetPolicy(_wall, AppPolicy.Ignore);
        Assert.Equal(ItemState.Update, _wall.State);
        Assert.DoesNotContain(_wall, _vm.Updates);
    }

    [Theory]
    [InlineData(UpdateMode.Off)]
    [InlineData(UpdateMode.Notify)]
    public void AutomaticWaitEndsWithAutomaticMode(UpdateMode mode)
    {
        _vm.Mode = mode;
        Assert.Equal(ItemState.Update, _wall.State); // steht wieder zum Klicken da
        Assert.Contains(_wall, _vm.Updates);
    }

    [Fact]
    public void RequestedWaitSurvivesTheModeChange()
    {
        _wall.UserWait = true; // der Benutzer hat selbst auf „Aktualisieren“ geklickt
        _vm.Mode = UpdateMode.Notify;
        Assert.Equal(ItemState.Waiting, _wall.State);
    }

    [Fact]
    public void HeadlineNamesUncheckedApps()
    {
        _vm.Skip(_wall);
        Assert.Equal(L("Alles aktuell", "Everything up to date"), _vm.Headline); // übersprungen ist nicht ungeprüft
        Set("Gimbo-Stats", "3.5.5", null);
        Assert.Equal(L("1 App nicht geprüft", "1 app not checked"), _vm.Headline);
        Set("Gimbo-Wall", "3.3.0", "3.3.0").Release = null;
        _wall.Settle();
        Assert.Equal(L("Noch nicht geprüft", "Not checked yet"), _vm.Headline);
    }

    private static string L(string de, string en) => Core.Util.L.T(de, en);
}
