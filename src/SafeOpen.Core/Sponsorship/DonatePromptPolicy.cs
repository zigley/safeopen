namespace SafeOpen.Core.Sponsorship;

public static class DonatePromptPolicy
{
    public const int ActionsBetweenPrompts = 10;

    public static void RecordSuccessfulAction(DonatePromptSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.SuccessfulActionCount++;
    }

    public static bool ShouldShowPrompt(DonatePromptSettings settings, bool isScanning)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (isScanning)
        {
            return false;
        }

        if (settings.DontShowAgain)
        {
            return false;
        }

        if (settings.SuccessfulActionCount < ActionsBetweenPrompts)
        {
            return false;
        }

        if ((settings.SuccessfulActionCount - settings.LastPromptAtActionCount) < ActionsBetweenPrompts)
        {
            return false;
        }

        return true;
    }

    public static void MarkPromptShown(DonatePromptSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.LastPromptAtActionCount = settings.SuccessfulActionCount;
    }
}
