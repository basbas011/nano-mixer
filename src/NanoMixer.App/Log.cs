namespace NanoMixer.App;

/// <summary>Klein logbestand naast de instellingen, voor als er iets misgaat.</summary>
public static class Log
{
    private const long MaxBytes = 512 * 1024;
    private static readonly Lock Gate = new();
    private static string? _last;

    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NanoMixer");

    public static void Error(Exception e) => Write(e.ToString());

    public static void Write(string message)
    {
        lock (Gate)
        {
            // Een fout die elke seconde terugkomt hoeft er maar één keer in.
            if (message == _last) return;
            _last = message;
            try
            {
                Directory.CreateDirectory(Folder);
                var file = new FileInfo(Path.Combine(Folder, "nanomixer.log"));
                if (file.Exists && file.Length > MaxBytes) file.Delete();
                File.AppendAllText(file.FullName, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
