using System.Diagnostics;
using Avalonia.Threading;

namespace NanoMixer.App.Ui;

/// <summary>Voegt snelle meldingen samen, zodat de vensters nooit achter de schuiven aan blijven tekenen.</summary>
internal static class Coalesce
{
    private const int LateMilliseconds = 150;
    private static double _latest = LateMilliseconds;

    /// <summary>Zolang een aanroep nog wacht komt er geen tweede bij. Even dringend als tekenen, zodat geen van beide blijft liggen.</summary>
    public static Action OnUiThread(Action action)
    {
        var waiting = 0;
        return () =>
        {
            if (Interlocked.Exchange(ref waiting, 1) == 1) return;
            var asked = Stopwatch.GetTimestamp();
            Dispatcher.UIThread.Post(() =>
            {
                Volatile.Write(ref waiting, 0);
                NoteDelay(Stopwatch.GetElapsedTime(asked).TotalMilliseconds);
                action();
            }, DispatcherPriority.Render);
        };
    }

    /// <summary>Schrijft op als het scherm achterloopt, zodat vertraging op een pc terug te vinden is.</summary>
    private static void NoteDelay(double milliseconds)
    {
        if (milliseconds < _latest) return;
        _latest = milliseconds * 2;
        Log.Write($"Slow: the window lagged {milliseconds:0} ms behind");
    }
}
