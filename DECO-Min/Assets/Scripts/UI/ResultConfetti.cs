using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class ResultConfetti : MonoBehaviour
{
    [SerializeField] private List<Sprite> sprites = new List<Sprite>();

    [Header("Opening Burst")]
    [SerializeField, Min(0)] private int openingCount = 48;
    [SerializeField, Min(0)] private float openingDuration = 0.8f;
    [SerializeField, Min(0)] private float openingSpawnHeight = 220f;

    [Header("Continuous Emission")]
    [SerializeField, Min(0)] private float piecesPerSecond = 3f;
    [SerializeField, Min(0)] private int maxActivePieces = 80;

    [Header("Size and Movement")]
    [SerializeField, Min(1)] private float minSize = 24f;
    [SerializeField, Min(1)] private float maxSize = 56f;
    [SerializeField, Min(1)] private float minFallSpeed = 150f;
    [SerializeField, Min(1)] private float maxFallSpeed = 280f;
    [SerializeField, Min(0)] private float horizontalDrift = 40f;
    [SerializeField, Min(0)] private float rotationSpeed = 110f;
    [SerializeField, Min(0)] private float depthRotationSpeed = 200f;

    private struct Piece
    {
        public RectTransform Rect;
        public Vector2 Velocity;
        public Vector3 Spin;
        public float Radius;
    }

    private readonly List<Piece> activePieces = new List<Piece>();
    private readonly Stack<Image> pooledImages = new Stack<Image>();
    private RectTransform overlay;
    private float openingElapsed;
    private int openingEmitted;
    private float emissionCredit;

    private void Update()
    {
        if (sprites.Count == 0 || maxActivePieces == 0 || FadeSceneTransition.IsTransitioning)
        {
            return;
        }

        if (overlay == null)
        {
            CreateOverlay();
        }

        Rect bounds = overlay.rect;
        if (bounds.width <= 0f || bounds.height <= 0f)
        {
            return;
        }

        float deltaTime = Time.unscaledDeltaTime;
        AdvancePieces(deltaTime, bounds.yMin);

        if (openingEmitted < openingCount)
        {
            openingElapsed += deltaTime;
            int target = openingDuration > 0f
                ? Mathf.FloorToInt(openingCount * Mathf.Clamp01(openingElapsed / openingDuration))
                : openingCount;
            Emit(target - openingEmitted, bounds, openingSpawnHeight);
            openingEmitted = target;
            return;
        }

        emissionCredit += piecesPerSecond * deltaTime;
        int count = Mathf.FloorToInt(emissionCredit);
        emissionCredit -= count;
        Emit(count, bounds, 0f);
    }

    private void CreateOverlay()
    {
        var layer = new GameObject("Result Confetti", typeof(RectTransform), typeof(Canvas));
        layer.layer = gameObject.layer;
        overlay = (RectTransform)layer.transform;
        overlay.SetParent(transform, false);
        overlay.SetAsLastSibling();
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.pivot = new Vector2(0.5f, 0.5f);
        overlay.offsetMin = Vector2.zero;
        overlay.offsetMax = Vector2.zero;

        var parentCanvas = GetComponent<Canvas>();
        var overlayCanvas = layer.GetComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingLayerID = parentCanvas.sortingLayerID;
        overlayCanvas.sortingOrder = Mathf.Min(parentCanvas.sortingOrder + 1, short.MaxValue);
    }

    private void Emit(int count, Rect bounds, float spawnHeight)
    {
        count = Mathf.Min(count, maxActivePieces - activePieces.Count);
        for (int i = 0; i < count; i++)
        {
            var sprite = PickSprite();
            if (sprite == null)
            {
                return;
            }

            var image = GetImage();
            image.sprite = sprite;
            Vector2 sourceSize = sprite.rect.size;
            float size = Random.Range(minSize, Mathf.Max(minSize, maxSize));
            var rect = image.rectTransform;
            rect.sizeDelta = sourceSize * (size / Mathf.Max(sourceSize.x, sourceSize.y));
            float radius = rect.sizeDelta.magnitude * 0.5f;
            float spawnY = bounds.yMax + radius + Random.Range(0f, spawnHeight);
            rect.anchoredPosition = new Vector2(Random.Range(bounds.xMin, bounds.xMax), spawnY);
            rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            image.gameObject.SetActive(true);
            activePieces.Add(new Piece
            {
                Rect = rect,
                Radius = radius,
                Velocity = new Vector2(Random.Range(-horizontalDrift, horizontalDrift),
                    -Random.Range(minFallSpeed, Mathf.Max(minFallSpeed, maxFallSpeed))),
                Spin = new Vector3(
                    Random.Range(-depthRotationSpeed, depthRotationSpeed),
                    Random.Range(-depthRotationSpeed, depthRotationSpeed),
                    Random.Range(-rotationSpeed, rotationSpeed))
            });
        }
    }

    private Sprite PickSprite()
    {
        int start = Random.Range(0, sprites.Count);
        for (int i = 0; i < sprites.Count; i++)
        {
            var sprite = sprites[(start + i) % sprites.Count];
            if (sprite != null)
            {
                return sprite;
            }
        }

        return null;
    }

    private Image GetImage()
    {
        if (pooledImages.Count > 0)
        {
            return pooledImages.Pop();
        }

        var item = new GameObject("Confetti Image", typeof(Image));
        item.layer = gameObject.layer;
        var image = item.GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(overlay, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = rect.anchorMin;
        rect.pivot = rect.anchorMin;
        image.raycastTarget = false;
        return image;
    }

    private void AdvancePieces(float deltaTime, float bottom)
    {
        for (int i = activePieces.Count - 1; i >= 0; i--)
        {
            Piece piece = activePieces[i];
            piece.Rect.anchoredPosition += piece.Velocity * deltaTime;
            piece.Rect.Rotate(piece.Spin * deltaTime, Space.Self);
            if (piece.Rect.anchoredPosition.y + piece.Radius < bottom)
            {
                Recycle(i);
            }
        }
    }

    private void Recycle(int index)
    {
        var image = activePieces[index].Rect.GetComponent<Image>();
        image.gameObject.SetActive(false);
        pooledImages.Push(image);
        int last = activePieces.Count - 1;
        activePieces[index] = activePieces[last];
        activePieces.RemoveAt(last);
    }

    private void OnDisable()
    {
        while (activePieces.Count > 0)
        {
            Recycle(activePieces.Count - 1);
        }

        openingElapsed = 0f;
        openingEmitted = 0;
        emissionCredit = 0f;
    }

    private void OnDestroy()
    {
        if (overlay != null)
        {
            Destroy(overlay.gameObject);
        }
    }
}
