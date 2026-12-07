using System.Xml.Serialization;
using UnityEngine;
using UnityEngine.UI;

public class MissionShineAnimation : MonoBehaviour
{
    [SerializeField] private Image _image;

    public float intensity = 1f;

    void Update()
    {
        _image.material.SetFloat("_Intensity", intensity);
    }
}
