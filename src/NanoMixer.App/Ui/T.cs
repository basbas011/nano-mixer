using NanoMixer.Core;

namespace NanoMixer.App.Ui;

/// <summary>Een tekst in twee talen voor in XAML: <c>{ui:T En='Done', Nl='Klaar'}</c>.</summary>
public sealed class T
{
    public string En { get; set; } = "";
    public string Nl { get; set; } = "";

    public string ProvideValue(IServiceProvider services) => Lang.T(En, Nl);
}
