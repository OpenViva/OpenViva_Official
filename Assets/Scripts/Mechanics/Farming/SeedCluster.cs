using UnityEngine;
using Viva.Interaction;

public class SeedCluster : MonoBehaviour, IItemInteractable
{
    [Header("Setup")]
    [SerializeField] private GameObject _seedPrefab;    // Simple seed visual
    [SerializeField] private int _seedCount = 10;       // Amount of seeds in this cluster
    [SerializeField] private float _palmSize = 0.05f;   // Seeds will be spawned within the player's palm

    [Header("Visuals")]
    [SerializeField] private GameObject _seedParent;    // GameObject under which seeds will be placed
    [SerializeField] private GameObject _packObject;    // Pack visual (for when not held)

    public InteractionType CurrentType => InteractionType.Grab;

    private bool _isHeld = false;   // Is this cluster being held?

    private void Awake()
    {
        _seedParent.SetActive(_isHeld);
        _packObject.SetActive(!_isHeld);

        SpawnSeeds();
    }

    // Spawn the seed visuals to be shown within the player's hand
    private void SpawnSeeds()
    {
        for (int i = 0; i < _seedCount; i++)
        {
            Transform seed = Instantiate(_seedPrefab).transform;
            seed.SetParent(_seedParent.transform);
            seed.localPosition = new Vector3(Random.Range(0, _palmSize), Random.Range(0, _palmSize));
            seed.Rotate(Vector3.right * Random.Range(0, 360f));
        }
    }
    
    public bool ExecuteAction(GameObject interactor, HandSide hand, Transform handTransform)
    {
        throw new System.NotImplementedException();
    }

    public void OnDropped(HandSide hand)
    {
        throw new System.NotImplementedException();
    }

    #region Helpers
    // Change cluster visual
    private void ToggleIsHeld()
    {
        _isHeld = !_isHeld;
        _seedParent.SetActive(_isHeld);
        _packObject.SetActive(!_isHeld);
    }
    #endregion
}
