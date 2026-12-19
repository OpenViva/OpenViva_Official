namespace Viva.CharacterFramework
{
    /// <summary>
    /// Source of in-game time
    /// </summary>
    public interface ITimeOfDayProvider
    {
        float Hour24 { get; }

        bool IsNight { get; }
    }
}