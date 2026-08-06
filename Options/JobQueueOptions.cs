namespace LibreOfficeToPdf.Options;

public sealed class JobQueueOptions
{
    public int ChannelCapacity { get; set; } = 50;
    public int JobRetentionHours { get; set; } = 24;
    public int CleanupIntervalMinutes { get; set; } = 30;
}
