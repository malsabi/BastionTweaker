namespace Bastion.Tests.Doubles;

/// <summary>
/// A clock that stands still until a test moves it forward.
/// </summary>
public sealed class FixedTimeProvider : TimeProvider
{
    #region Fields
    private DateTimeOffset now;
    #endregion

    public FixedTimeProvider(DateTimeOffset now)
    {
        this.now = now;
    }

    #region Public Methods
    public void Advance(TimeSpan duration)
    {
        now = now.Add(duration);
    }
    #endregion

    #region Override Methods
    public override DateTimeOffset GetUtcNow()
    {
        return now.ToUniversalTime();
    }
    #endregion
}
