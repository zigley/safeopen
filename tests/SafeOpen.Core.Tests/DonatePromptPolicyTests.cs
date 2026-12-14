using SafeOpen.Core.Sponsorship;

namespace SafeOpen.Core.Tests;

public sealed class DonatePromptPolicyTests
{
    [Fact]
    public void First_run_does_not_show_prompt()
    {
        var settings = new DonatePromptSettings();

        Assert.False(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
    }

    [Fact]
    public void Does_not_show_before_ten_successful_actions()
    {
        var settings = new DonatePromptSettings();
        for (var i = 0; i < 9; i++)
        {
            DonatePromptPolicy.RecordSuccessfulAction(settings);
        }

        Assert.Equal(9, settings.SuccessfulActionCount);
        Assert.False(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
    }

    [Fact]
    public void Shows_at_ten_actions_when_never_prompted()
    {
        var settings = new DonatePromptSettings();
        for (var i = 0; i < 10; i++)
        {
            DonatePromptPolicy.RecordSuccessfulAction(settings);
        }

        Assert.True(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
    }

    [Fact]
    public void Cadence_requires_ten_actions_since_last_prompt()
    {
        var settings = new DonatePromptSettings();
        for (var i = 0; i < 10; i++)
        {
            DonatePromptPolicy.RecordSuccessfulAction(settings);
        }

        Assert.True(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
        DonatePromptPolicy.MarkPromptShown(settings);
        Assert.Equal(10, settings.LastPromptAtActionCount);
        Assert.False(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));

        for (var i = 0; i < 9; i++)
        {
            DonatePromptPolicy.RecordSuccessfulAction(settings);
        }

        Assert.False(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));

        DonatePromptPolicy.RecordSuccessfulAction(settings);
        Assert.True(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
    }

    [Fact]
    public void DontShowAgain_suppresses_prompt()
    {
        var settings = new DonatePromptSettings
        {
            DontShowAgain = true,
            SuccessfulActionCount = 100,
            LastPromptAtActionCount = 0
        };

        Assert.False(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
    }

    [Fact]
    public void Scanning_suppresses_prompt()
    {
        var settings = new DonatePromptSettings
        {
            SuccessfulActionCount = 100,
            LastPromptAtActionCount = 0
        };

        Assert.False(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: true));
        Assert.True(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
    }

    [Fact]
    public void RecordSuccessfulAction_increments_count()
    {
        var settings = new DonatePromptSettings();
        DonatePromptPolicy.RecordSuccessfulAction(settings);
        DonatePromptPolicy.RecordSuccessfulAction(settings);
        Assert.Equal(2, settings.SuccessfulActionCount);
    }

    [Fact]
    public void MarkPromptShown_claims_slot_so_batch_successes_do_not_reprompt()
    {
        var settings = new DonatePromptSettings();
        for (var i = 0; i < 10; i++)
        {
            DonatePromptPolicy.RecordSuccessfulAction(settings);
        }

        Assert.True(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
        DonatePromptPolicy.MarkPromptShown(settings);

        // Additional successes that finish while a modal prompt is open must not re-qualify
        // until another full cadence elapses.
        DonatePromptPolicy.RecordSuccessfulAction(settings);
        DonatePromptPolicy.RecordSuccessfulAction(settings);
        Assert.False(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
    }

    [Fact]
    public void After_mark_shown_requires_full_cadence_again_even_after_many_actions()
    {
        var settings = new DonatePromptSettings();
        for (var i = 0; i < 10; i++)
        {
            DonatePromptPolicy.RecordSuccessfulAction(settings);
        }

        DonatePromptPolicy.MarkPromptShown(settings);

        for (var i = 0; i < 9; i++)
        {
            DonatePromptPolicy.RecordSuccessfulAction(settings);
        }

        Assert.False(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
        DonatePromptPolicy.RecordSuccessfulAction(settings);
        Assert.True(DonatePromptPolicy.ShouldShowPrompt(settings, isScanning: false));
    }
}
