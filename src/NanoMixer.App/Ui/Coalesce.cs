using Avalonia.Threading;

namespace NanoMixer.App.Ui;

/// <summary>Voegt snelle meldingen samen, zodat de vensters nooit achter de schuiven aan blijven tekenen.</summary>
internal static class Coalesce
{
    /// <summary>Zolang een aanroep nog wacht komt er geen tweede bij; tekenen gaat voor.</summary>
    public static Action OnUiThread(Action action)
    {
        var waiting = 0;
        return () =>
        {
            if (Interlocked.Exchange(ref waiting, 1) == 1) return;
            Dispatcher.UIThread.Post(() =>
            {
                Volatile.Write(ref waiting, 0);
                action();
            }, DispatcherPriority.Background);
        };
    }
}
