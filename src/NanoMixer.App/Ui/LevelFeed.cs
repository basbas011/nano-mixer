using Avalonia.Controls;

namespace NanoMixer.App.Ui;

/// <summary>Geeft een venster de geluidsmeters zolang het zichtbaar is; anders hoeft er niet gemeten te worden.</summary>
internal static class LevelFeed
{
    public static void Attach(Window window, IMixer mixer, Action<IReadOnlyList<float>> show, Action<bool>? visible = null)
    {
        var changed = Coalesce.OnUiThread(() => show(mixer.Levels));
        var active = false;
        Update();
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Avalonia.Visual.IsVisibleProperty || e.Property == Window.WindowStateProperty) Update();
        };

        void Update()
        {
            var wanted = window.IsVisible && window.WindowState != WindowState.Minimized;
            if (wanted == active) return;
            active = wanted;
            if (wanted) mixer.LevelsChanged += changed;
            else mixer.LevelsChanged -= changed;
            visible?.Invoke(wanted);
        }
    }
}
