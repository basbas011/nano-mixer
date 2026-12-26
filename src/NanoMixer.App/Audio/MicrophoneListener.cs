using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace NanoMixer.App.Audio;

/// <summary>
/// Houdt de microfoon open, want Windows meet hem alleen als een programma luistert.
/// Het geluid zelf wordt meteen weggegooid.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal sealed class MicrophoneListener : IDisposable
{
    private static readonly PropertyKey Enumerator = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 24);
    private MMDevice? _device;
    private volatile WasapiRecorder? _recorder;
    private string? _id;
    private volatile bool _stopped;

    /// <param name="id">De microfoon, of null om te stoppen.</param>
    public void Listen(MMDeviceEnumerator devices, string? id)
    {
        if (id == _id && !_stopped) return;
        Close();
        _id = id;
        if (id is null) return;
        try
        {
            _device = devices.GetDevice(id);
            // Een Bluetooth-headset schakelt over op telefoonkwaliteit zodra de microfoon opengaat.
            if (_device.Properties.Contains(Enumerator) && _device.Properties[Enumerator].Value is string bus && bus.StartsWith("BTH", StringComparison.OrdinalIgnoreCase)) return;
            var recorder = new WasapiRecorderBuilder().WithDevice(_device).WithSharedMode().Build();
            _recorder = recorder;
            // Vanzelf gestopt, bijvoorbeeld door een ander geluidsformaat: straks opnieuw proberen.
            recorder.RecordingStopped += (_, _) => _stopped |= ReferenceEquals(_recorder, recorder);
            recorder.StartRecording();
        }
        catch (Exception e)
        {
            // Bijvoorbeeld als de privacy-instellingen van Windows de microfoon blokkeren. Pas bij een andere microfoon opnieuw proberen.
            Log.Error(e);
            Release();
        }
    }

    private void Close()
    {
        Release();
        _id = null;
        _stopped = false;
    }

    private void Release()
    {
        var recorder = _recorder;
        _recorder = null;
        recorder?.Dispose();
        _device?.Dispose();
        _device = null;
    }

    public void Dispose() => Close();
}
