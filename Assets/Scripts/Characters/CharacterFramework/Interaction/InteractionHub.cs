using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Viva.CharacterFramework
{
    [DisallowMultipleComponent]
    public sealed class InteractionHub : MonoBehaviour, IInteractionHandler
    {
        public enum PlatformMode
        {
            Auto,
            Desktop,
            VR
        }

        public static InteractionHub Instance { get; private set; }

        [SerializeField] private PlatformMode platformMode = PlatformMode.Auto;

        [SerializeField] private MonoBehaviour[] initialProviders = System.Array.Empty<MonoBehaviour>();

        private readonly List<IInteractionProvider> providers = new List<IInteractionProvider>();
        private InteractionRequestHandler providerHandler;
        private PlatformMask activePlatform = PlatformMask.Desktop;

        public PlatformMask ActivePlatform => activePlatform;

        public event InteractionProcessedHandler InteractionProcessed;

        #region Lifecycle
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[Interaction Hub] Duplicate hub found, disabling this one!", this);
                enabled = false;
                return;
            }

            Instance = this;
            providerHandler = OnProviderRequest;
            RefreshPlatform();

            for (int i = 0; i < initialProviders.Length; i++)
            {
                if (initialProviders[i] == null) continue;

                if (initialProviders[i] is IInteractionProvider provider)
                {
                    RegisterProvider(provider);
                }
                else
                {
                    Debug.LogWarning($"[Interaction Hub] {initialProviders[i].name} does not implement IInteractionProvider.", this);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance != this) return;

            for (int i = 0; i < providers.Count; i++)
            {
                providers[i].InteractionRequested -= providerHandler;
            }
            providers.Clear();
            Instance = null;
        }

        private void Update()
        {
            if (platformMode == PlatformMode.Auto)
            {
                RefreshPlatform();
            }
        }

        private void RefreshPlatform()
        {
            switch (platformMode)
            {
                case PlatformMode.Desktop:
                    activePlatform = PlatformMask.Desktop;
                    break;
                case PlatformMode.VR:
                    activePlatform = PlatformMask.VR;
                    break;
                default:
                    activePlatform = XRSettings.isDeviceActive ? PlatformMask.VR : PlatformMask.Desktop;
                    break;
            }
        }
        #endregion

        #region Public API
        public void RegisterProvider(IInteractionProvider provider)
        {
            if (provider == null || providers.Contains(provider)) return;
            if (providerHandler == null)
            {
                providerHandler = OnProviderRequest;
            }

            providers.Add(provider);
            provider.InteractionRequested += providerHandler;
        }

        public void UnregisterProvider(IInteractionProvider provider)
        {
            if (provider == null) return;
            if (!providers.Remove(provider)) return;
            if(providerHandler != null)
            {
                provider.InteractionRequested -= providerHandler;
            }
        }

        public static void TryRegister(IInteractionProvider provider)
        {
            if (Instance != null)
            {
                Instance.RegisterProvider(provider);
            }
        }

        public static void TryUnregister(IInteractionProvider provider)
        {
            if (Instance != null)
            {
                Instance.UnregisterProvider(provider);
            }
        }

        private void OnProviderRequest(IInteractable target, in InteractionContext context)
        {
            Submit(target, in context);
        }

        public InteractionResult Submit(IInteractable target, in InteractionContext context)
        {
            if (target == null)
            {
                return InteractionResult.Rejected;
            }

            if (target is UnityEngine.Object unityObject && unityObject == null)
            {
                return InteractionResult.Rejected;
            }

            if (!IsSourceAllowed(context.Source))
            {
                return InteractionResult.Rejected;
            }

            if (context.Type == InteractionType.None)
            {
                return InteractionResult.Rejected;
            }

            if (context.Definition != null && !context.Definition.IsAvailableOn(ActivePlatform))
            {
                return InteractionResult.Rejected;
            }

            if (!target.CanInteract(in context))
            {
                return InteractionResult.Rejected;
            }

            InteractionResult result = target.Interact(in context);
            InteractionProcessed?.Invoke(target, in context, result);
            return result;
        }
        #endregion

        #region Helpers
        private bool IsSourceAllowed(InteractionSource source)
        {
            switch (source)
            {
                case InteractionSource.DesktopMouse:
                case InteractionSource.DesktopWheel:
                    return (activePlatform & PlatformMask.Desktop) != 0;
                case InteractionSource.VRGesture:
                case InteractionSource.VRWheel:
                    return (activePlatform & PlatformMask.VR) != 0;
                default:
                    return true; // UI buttons and scripted calls work everywhere.
            }
        }
        #endregion
    }
}