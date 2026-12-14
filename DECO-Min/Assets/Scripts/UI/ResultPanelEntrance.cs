using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class ResultPanelEntrance : MonoBehaviour
{
    [SerializeField] private GameObject buttonRoot;
    [SerializeField, Min(0.01f)] private float duration = 2f;
    [SerializeField, Min(0f)] private float offscreenPadding = 24f;
    private static readonly AnimationCurve Motion = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0f),
        new Keyframe(0.48f, 0.7f, 1.8f, 1.8f),
        new Keyframe(0.72f, 1.11f, 0f, 0f),
        new Keyframe(0.86f, 0.98f, 0f, 0f),
        new Keyframe(1f, 1f, 0f, 0f));

    private void Awake()
    {
        if (buttonRoot != null)
        {
            buttonRoot.SetActive(false);
        }
    }

    private IEnumerator Start()
    {
        var panel = (RectTransform)transform;
        var canvas = GetComponentInParent<Canvas>().rootCanvas;
        Canvas.ForceUpdateCanvases();

        Vector2 restingPosition = panel.anchoredPosition;
        Vector2 startPosition = GetOffscreenPosition(panel, (RectTransform)canvas.transform);
        panel.anchoredPosition = startPosition;

        while (FadeSceneTransition.IsTransitioning)
        {
            yield return null;
        }

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float progress = Motion.Evaluate(elapsed / duration);
            panel.anchoredPosition = Vector2.LerpUnclamped(startPosition, restingPosition, progress);
            yield return null;
        }

        panel.anchoredPosition = restingPosition;
        if (buttonRoot != null)
        {
            buttonRoot.SetActive(true);
        }
    }

    private Vector2 GetOffscreenPosition(RectTransform panel, RectTransform canvas)
    {
        // PanelRoot's children extend beyond its own RectTransform.
        Transform parent = panel.parent;
        Bounds panelBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, panel);
        var canvasCorners = new Vector3[4];
        canvas.GetWorldCorners(canvasCorners);
        float canvasLeft = float.PositiveInfinity;
        foreach (Vector3 corner in canvasCorners)
        {
            canvasLeft = Mathf.Min(canvasLeft, parent.InverseTransformPoint(corner).x);
        }

        float offset = Mathf.Min(0f, canvasLeft - panelBounds.max.x - offscreenPadding);
        return panel.anchoredPosition + Vector2.right * offset;
    }
}
