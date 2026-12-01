using UnityEngine;

public class EnterCanvasView : MonoBehaviour
{
    private Player _player;
    private bool _isViewEntered = false;
    private Camera _playerCamera;
    private Camera canvasCamera;
    private bool _isInRange = false;
    private bool _started = false;

    private void Awake()
    {
        _player = FindFirstObjectByType<Player>();
        _playerCamera = Camera.main;
        canvasCamera = GetComponent<Camera>();
    }

    private void OnEnable()
    {
        if (_player != null && _started == true) AssignInputs();
    }

    private void Start()
    {
        AssignInputs();
        _started = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player")) { _isInRange = true; } 
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player")) { _isInRange = false; }
    }

    private void ToggleView()
    {
        if (!_isInRange) return;

        _isViewEntered = !_isViewEntered;

        Globals.handleMovement = !_isViewEntered;
        Globals.handleKBLook = !_isViewEntered;
        Globals.allowMenuOpen = !_isViewEntered;

        _playerCamera.enabled = !_isViewEntered;
        canvasCamera.enabled = _isViewEntered;

        Cursor.lockState = _isViewEntered ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = _isViewEntered;
    }

    private void OnDisable()
    {
        if (_player != null) UnassignInputs();
    }

    private void AssignInputs()
    {
        _player.Controls.Viva.UniversalInteract.performed += context => ToggleView();
    }

    private void UnassignInputs()
    {
        _player.Controls.Viva.UniversalInteract.performed -= context => ToggleView();
    }
}
