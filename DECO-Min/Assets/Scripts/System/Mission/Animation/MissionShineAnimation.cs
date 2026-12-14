using UnityEngine;
using UnityEngine.UI;

public class MissionShineAnimation : MonoBehaviour
{
    [SerializeField] private Image _image;

    public float intensity = 1f;
    public Vector2 startOffset;
    

    void Update()
    {
        _image.material.SetFloat("_Intensity", intensity);
        _image.material.SetVector("_StartOffset", startOffset);
    }

    public void SetButtons()
    {
        MissionOrderSystem.Instance.SetButtons(true);
    }
}
