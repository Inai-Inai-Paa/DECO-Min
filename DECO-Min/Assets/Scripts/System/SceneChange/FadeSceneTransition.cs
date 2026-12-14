using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class FadeSceneTransition : MonoBehaviour
{
    private const float FadeDuration = 0.75f;
    private static FadeSceneTransition activeTransition;

    public static bool IsTransitioning => activeTransition != null;

    public static void Load(string sceneName)
    {
        if (IsTransitioning)
        {
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Cannot load scene '{sceneName}'. Check the build scene list.");
            return;
        }

        var overlay = new GameObject("Scene Transition Fade", typeof(Canvas));
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        DontDestroyOnLoad(overlay);

        var panel = new GameObject("Black Overlay", typeof(Image));
        panel.transform.SetParent(overlay.transform, false);
        var image = panel.GetComponent<Image>();
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = Vector2.zero;
        image.rectTransform.offsetMax = Vector2.zero;
        image.color = new Color(0f, 0f, 0f, 0f);
        image.raycastTarget = false;

        activeTransition = overlay.AddComponent<FadeSceneTransition>();
        activeTransition.StartCoroutine(activeTransition.Run(sceneName, image));
    }

    private IEnumerator Run(string sceneName, Image overlay)
    {
        yield return Fade(overlay, 0f, 1f);
        yield return SceneManager.LoadSceneAsync(sceneName);
        yield return Fade(overlay, 1f, 0f);
        Destroy(gameObject);
    }

    private static IEnumerator Fade(Image overlay, float start, float end)
    {
        for (float elapsed = 0f; elapsed < FadeDuration; elapsed += Time.unscaledDeltaTime)
        {
            overlay.color = new Color(0f, 0f, 0f, Mathf.Lerp(start, end, elapsed / FadeDuration));
            yield return null;
        }

        overlay.color = new Color(0f, 0f, 0f, end);
    }
}
