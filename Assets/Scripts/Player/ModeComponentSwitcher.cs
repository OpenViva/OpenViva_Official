using UnityEngine;

public class ModeComponentSwitcher : MonoBehaviour
{
    [SerializeField] private MonoBehaviour[] _vrComponents;

    private bool _vrActive;

    public bool VRActive
    {
        get => _vrActive;
        set
        {
            if (_vrActive == value) return;
            _vrActive = value;
            ApplyMode();
        }
    }

    private void OnValidate()
    {
        ApplyMode();
    }

    private void ApplyMode()
    {
        if (_vrComponents == null || _vrComponents.Length == 0) return;

        foreach (MonoBehaviour comp in _vrComponents)
        {
            if (comp == null) continue;
            comp.enabled = _vrActive;
        }
    }

    public void Refresh()
    {
        ApplyMode();
    }
}
