namespace Viva.CharacterFramework
{
    public interface IInteractionProvider
    {
        /// <summary>Which input family this provider represents</summary>
        InteractionSource Source { get; }

        /// <summary>False when the provider is disabled or its device is unavailable</summary>
        bool IsActive { get; }

        /// <summary>Raised whenever the player performs an interaction on a target</summary>
        event InteractionRequestHandler InteractionRequested;
    }
}