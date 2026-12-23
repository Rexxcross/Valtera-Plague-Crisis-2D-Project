using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Pasang di Sector01 / Sector02 (objek induk).
/// Hover = membesar + sedikit lebih terang. Terkunci = redup + bergetar saat diklik.
/// </summary>
[DisallowMultipleComponent]
public class SectorHover : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("Referensi")]
    [Tooltip("Nama scene sektor (mis. Scn_Sector2) untuk cek status kunci otomatis dari GameProgress.")]
    [SerializeField] private string sceneName;
    [Tooltip("Gambar sektor (Sector01Art)")]
    [SerializeField] private Image art;
    [Tooltip("Objek ikon gembok (Locked)")]
    [SerializeField] private GameObject lockedIcon;

    [Header("Status")]
    [SerializeField] private bool isLocked = true;

    [Header("Tampilan")]
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float lockedHoverScale = 1.03f;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color hoverColor = new Color(1.15f, 1.15f, 1.15f, 1f);
    [SerializeField] private Color lockedColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    [SerializeField] private Color lockedHoverColor = new Color(0.7f, 0.7f, 0.7f, 1f);
    [SerializeField] private float speed = 14f;

    [Header("Event")]
    [Tooltip("Dipanggil saat sektor terbuka dan diklik (isi dengan load scene)")]
    public UnityEvent onEnterSector;

    private RectTransform rect;
    private bool hovering;
    private bool shaking;
    private Vector3 targetScale = Vector3.one;
    private Color targetColor = Color.white;
    private Vector2 basePos;

    private void Awake()
    {
        rect = (RectTransform)transform;
        if (art == null) art = GetComponentInChildren<Image>();
    }

    private void OnEnable()
    {
        basePos = rect.anchoredPosition;
        hovering = false;
        SyncWithProgress();
        Refresh(true);
    }

    private void Update()
    {
        // unscaledDeltaTime supaya tetap jalan walau Time.timeScale = 0
        float t = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
        rect.localScale = Vector3.Lerp(rect.localScale, targetScale, t);
        if (art != null) art.color = Color.Lerp(art.color, targetColor, t);
    }

    public bool IsLocked => isLocked;

    /// <summary>Sinkronkan status kunci otomatis jika sceneName diisi.</summary>
    public void SyncWithProgress()
    {
        if (string.IsNullOrWhiteSpace(sceneName))
            return;

        int index = GameProgress.IndexOf(sceneName.Trim());
        if (index >= 0)
            isLocked = !GameProgress.IsUnlocked(index);
    }

    public void SetLocked(bool locked, bool instant = false)
    {
        isLocked = locked;
        Refresh(instant);
    }

    private void Refresh(bool instant)
    {
        if (lockedIcon != null) lockedIcon.SetActive(isLocked);

        float s = isLocked ? (hovering ? lockedHoverScale : 1f)
                           : (hovering ? hoverScale : 1f);
        Color c = isLocked ? (hovering ? lockedHoverColor : lockedColor)
                           : (hovering ? hoverColor : normalColor);
        c.a = 1f; // alpha selalu penuh, tidak pernah transparan

        targetScale = Vector3.one * s;
        targetColor = c;

        if (instant)
        {
            rect.localScale = targetScale;
            if (art != null) art.color = targetColor;
        }
    }

    public void OnPointerEnter(PointerEventData e) { hovering = true;  Refresh(false); }
    public void OnPointerExit(PointerEventData e)  { hovering = false; Refresh(false); }

    public void OnPointerClick(PointerEventData e)
    {
        if (isLocked)
        {
            PlayLockedFeedback();
            return;
        }
        onEnterSector?.Invoke();
    }

    /// <summary>Getaran kecil sebagai tanda sektor masih terkunci.</summary>
    public void PlayLockedFeedback()
    {
        if (!shaking && gameObject.activeInHierarchy)
            StartCoroutine(Shake());
    }

    private IEnumerator Shake()
    {
        shaking = true;
        const float duration = 0.25f;
        const float strength = 8f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float fade = 1f - t / duration;
            float offset = Mathf.Sin(t * 60f) * strength * fade;
            rect.anchoredPosition = basePos + new Vector2(offset, 0f);
            yield return null;
        }
        rect.anchoredPosition = basePos;
        shaking = false;
    }
}
