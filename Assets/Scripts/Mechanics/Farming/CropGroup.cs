using System.Collections.Generic;
using UnityEngine;

public class CropGroup : MonoBehaviour
{
    [SerializeField] private List<GameObject> _list;

    public void SetPlantScales(float scale)
    {
        foreach (GameObject plant in _list)
        {
            plant.transform.localScale = Vector3.one * scale;
        }
    }

    public int GetCount()
    {
        return _list.Count;
    }
}
