namespace PersonalOS.Infrastructure.Persistence;

public static class AppDataPaths
{
    public static string RootDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PersonalOS");

    public static string DataDirectory => Path.Combine(RootDirectory, "Data");
    public static string DatabaseFilePath => Path.Combine(DataDirectory, "personalos.db");
    public static string BackupsDirectory => Path.Combine(RootDirectory, "Backups");
    public static string LogsDirectory => Path.Combine(RootDirectory, "Logs");
    public static string AttachmentsDirectory => Path.Combine(RootDirectory, "Attachments");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(AttachmentsDirectory);
    }
}
