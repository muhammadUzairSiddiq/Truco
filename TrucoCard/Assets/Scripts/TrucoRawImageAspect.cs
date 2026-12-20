using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Keeps a RawImage's texture at its native aspect ratio inside any rect (letterbox via uvRect,
/// texture must use Clamp wrap + transparent edges). Auto-attached to every RawImage showing "Logo".
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RawImage))]
public sealed class TrucoRawImageAspect : MonoBehaviour
{
    RawImage _image;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachToLogos();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToLogos();

    public static void AttachToLogos()
    {
        foreach (var raw in Object.FindObjectsByType<RawImage>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Attach(raw);
    }

    public static void Attach(RawImage raw)
    {
        if (raw == null || raw.texture == null || raw.texture.name != "Logo") return;
        var fit = raw.GetComponent<TrucoRawImageAspect>() ?? raw.gameObject.AddComponent<TrucoRawImageAspect>();
        fit.Apply();
    }

    void OnEnable() => Apply();
    void OnRectTransformDimensionsChange() => Apply();

    public void Apply()
    {
        if (_image == null) _image = GetComponent<RawImage>();
        var tex = _image != null ? _image.texture : null;
        var rect = ((RectTransform)transform).rect;
        if (tex == null || rect.width <= 0 || rect.height <= 0 || tex.height <= 0) return;
        float boxAspect = rect.width / rect.height;
        float texAspect = (float)tex.width / tex.height;
        if (boxAspect > texAspect)
        {
            float w = boxAspect / texAspect;
            _image.uvRect = new Rect(-(w - 1f) * .5f, 0f, w, 1f);
        }
        else
        {
            float h = texAspect / boxAspect;
            _image.uvRect = new Rect(0f, -(h - 1f) * .5f, 1f, h);
        }
    }
}
