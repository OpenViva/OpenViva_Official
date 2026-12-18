namespace Viva.CharacterFramework
{
    public interface IInteractionHandler
    {
        /// <summary>The platform currently in use (Desktop or VR)</summary>
        PlatformMask ActivePlatform { get; }

        /// <summary>Validates and delivers a request to the target</summary>
        InteractionResult Submit(IInteractable target, in InteractionContext context);

        /// <summary>Starts listening to a provider (safe to call repeatedly)</summary>
        void RegisterProvider(IInteractionProvider provider);

        /// <summary>Stops listening to a provider (safe to call when not registered)</summary>
        void UnregisterProvider(IInteractionProvider provider);

        /// <summary>Raised after every processed request whatever the result</summary>
        event InteractionProcessedHandler InteractionProcessed;
    }
}