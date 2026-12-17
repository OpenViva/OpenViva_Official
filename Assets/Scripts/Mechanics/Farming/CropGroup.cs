using UnityEngine;
using System.Collections.Generic;

// This class manages a group of crops (farm plot)
public class CropGroup : MonoBehaviour
{
    // FIELDS

    // Serialized
    [SerializeField][Min(0.01f)] private float _groupArea = 7.5f;   // The area this group occupies
    [SerializeField][Min(0.01f)] private float _cropSpacing = 1.5f; // The space between crop spaces
    [SerializeField] private GameObject _cropSpacePrefab;           // GameObject that allows player to plants seeds

    // Private
    private List<Vector3> _cropPositions = new();   // Positons of crop spaces

    // PROPERTIES

    private void Awake()
    {
        GenerateGrid();
        PlaceCropSpaces(); // Later: move so that it's only called when group is unlocked
    }

    // Determine locations of crop spaces for planting
    private void GenerateGrid()
    {
        // Check if values are negative or zero to prevent infini-loops
        if (_groupArea <= 0 || _cropSpacing <= 0)
        {
            Debug.LogWarning("Group area and crop spacing cannot be <= 0. Group destroyed.");
            Destroy(gameObject);
        }

        // Store list of positons. A crop space will be instantiated at each
        _cropPositions = new();
        Vector3 current = new(-_cropSpacing, -_cropSpacing);

        // Determine positions
        while (current.x > -_groupArea)
        {
            while (current.y > -_groupArea)
            {
                // Groups shouldn't have > 64 crops for design reasons.
                if (_cropPositions.Count > MAX_CROPS)
                {
                    Debug.LogWarning("This crop group has an excessive amount of crops.");
                    return;
                }

                _cropPositions.Add(current);
                current.y -= _cropSpacing;
            }
            current.y = -_cropSpacing;
            current.x -= _cropSpacing;
        }
    }

    // Place spaces for seeds to be planted in
    private void PlaceCropSpaces()
    {
        foreach (Vector3 position in _cropPositions)
        {
            Transform crop = Instantiate(_cropSpacePrefab).transform;
            crop.SetParent(transform);
            crop.SetLocalPositionAndRotation(position, Quaternion.identity);
        }
    }

    #region Development
    private int MAX_CROPS = 64;

    // Draw preview of where crops will be placed in the group.
    private void OnDrawGizmosSelected()
    {
        // Set color & make sure gizmos are drawn in the correct place
        Gizmos.color = Color.purple;
        Gizmos.matrix = transform.localToWorldMatrix;

        // Prevent infini-loops
        if (_groupArea <= 0 || _cropSpacing <= 0)
        {
            Debug.LogError("Ensure _groupArea & _cropSpacing is positive. " +
                "You might be in debug mode, if you didn't know.");
            // Draw a red square (error)
            Gizmos.color = Color.red;
            Gizmos_DrawArea();
            return;
        }

        Gizmos_DrawArea();
        GenerateGrid(); // Get crop positions and amount

        // Prevent editor crash
        if (_cropPositions.Count > MAX_CROPS)
        {
            Gizmos.color = Color.red;
            Gizmos_DrawArea();
            return;
        }

        Gizmos_DrawCropPositions();
    }

    // Draw a square showing space allocated for group
    private void Gizmos_DrawArea()
    {
        Vector3[] points =
        {
            new Vector3(0, 0),
            new Vector3(-_groupArea, 0),
            new Vector3(-_groupArea, -_groupArea),
            new Vector3(0, -_groupArea)
        };

        for (int i = 0; i < points.Length; i++)
            Gizmos.DrawLine(points[i], points[(i + 1) % points.Length]);
    }

    // Draw lines where crop spaces will be placed
    private void Gizmos_DrawCropPositions()
    {
        foreach (Vector3 position in _cropPositions)
            Gizmos.DrawLine(position + -Vector3.forward, position + Vector3.forward);
    }
    #endregion
}
