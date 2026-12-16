using UnityEngine;

[CreateAssetMenu(fileName = "Seed", menuName = "Scriptable Objects/Seed")]
public class Seed : ScriptableObject
{
    public enum SeedType
    {
        None,
        Wheat,
        Miki,
        Amakagi
    }
    public SeedType Type;

    public float TimeToMaturity;    // How long it takes for this seed to grow
    // public int Durability;          // TBC - How many times it can be bitten by a pest
    // public int PestFavoribility;    // TBC - How likely it is to attract a pest
    public GameObject CropPrefab;   // The seed's plant GameObject
}
