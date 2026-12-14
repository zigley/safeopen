namespace SafeOpen.Core.Sponsorship;

public sealed class DonatePromptSettings
{
    public bool DontShowAgain { get; set; }
    public int SuccessfulActionCount { get; set; }
    public int LastPromptAtActionCount { get; set; }
}
