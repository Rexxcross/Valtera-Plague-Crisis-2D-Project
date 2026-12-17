using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Perangkap tikus. Dibuat oleh PlayerTrapPlacer (tidak perlu dipasang manual).
/// Tikus yang mendekat tertangkap permanen. Deteksi lewat RatEnemy.All + jarak
/// (tidak butuh collider).
/// </summary>
public class RatTrap : MonoBehaviour
{
    /// <summary>Terpanggil saat tikus tertangkap (untuk skor, efek, atau tutorial).</summary>
    public static event Action<RatTrap, GameObject> RatCaught;

    private static Sprite defaultTrapSprite;

    private float radius = 0.7f;
    private float lifetime = 25f;
    private AudioClip catchClip;
    private float volume = 0.9f;

    private SpriteRenderer sr;
    private Color baseColor;
    private float age;
    private float scanTimer;
    private bool used;
    private bool initialized;

    public void Setup(
        float trapRadius, float trapLifetime, Sprite sprite, Color color,
        AudioClip caughtClip, float sfxVolume, string sortingLayer, int order)
    {
        initialized = true;
        radius = Mathf.Max(0.15f, trapRadius);
        lifetime = Mathf.Max(1f, trapLifetime);
        catchClip = caughtClip;
        volume = sfxVolume;

        // Pastikan posisi Z selalu di bidang 2D utama agar tidak tertutup kamera/ground.
        Vector3 p = transform.position;
        transform.position = new Vector3(p.x, p.y, 0f);

        sr = GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = gameObject.AddComponent<SpriteRenderer>();

        if (!string.IsNullOrEmpty(sortingLayer) && SortingLayer.NameToID(sortingLayer) != 0)
            sr.sortingLayerName = sortingLayer;

        // Minimal order 15 agar selalu tampil di atas tilemap tanah (-1Ground / Ground).
        sr.sortingOrder = Mathf.Max(order, 15);

        if (sprite != null)
        {
            sr.sprite = sprite;
            transform.localScale = Vector3.one;
        }
        else
        {
            sr.sprite = GetDefaultTrapSprite();
            transform.localScale = Vector3.one * (radius * 2f);
        }

        // Lindungi dari warna transparan (Alpha 0) di Inspector PlayerTrapPlacer.
        if (color.a <= 0.05f)
        {
            if (color.r <= 0.01f && color.g <= 0.01f && color.b <= 0.01f)
                color = new Color(1f, 0.55f, 0.1f, 1f);
            else
                color.a = 1f;
        }

        sr.color = color;
        baseColor = color;
    }

    private void Start()
    {
        if (!initialized)
        {
            Setup(radius, lifetime, null, new Color(1f, 0.55f, 0.1f, 1f), null, volume, "Default", 15);
        }
    }

    private void Update()
    {
        if (used || sr == null)
            return;

        age += Time.deltaTime;

        float remaining = lifetime - age;

        if (remaining <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // Berkedip di 4 detik terakhir sebagai tanda akan hilang.
        if (remaining < 4f)
        {
            Color c = baseColor;
            c.a = Mathf.Lerp(0.3f, 1f, Mathf.PingPong(Time.time * 6f, 1f));
            sr.color = c;
        }

        scanTimer -= Time.deltaTime;

        if (scanTimer > 0f)
            return;

        scanTimer = 0.05f;
        Scan();
    }

    private void Scan()
    {
        float r2 = radius * radius;
        Vector2 pos = transform.position;

        for (int i = 0; i < RatEnemy.All.Count; i++)
        {
            RatEnemy rat = RatEnemy.All[i];

            if (rat == null || !rat.isActiveAndEnabled)
                continue;

            Vector2 d = (Vector2)rat.transform.position - pos;

            if (d.sqrMagnitude > r2)
                continue;

            Catch(rat);
            return;
        }
    }

    private void Catch(RatEnemy rat)
    {
        used = true;

        RatCaught?.Invoke(this, rat.gameObject);

        DustBurst.Spawn(rat.transform.position, new Color(1f, 0.7f, 0.2f), 12);
        RuntimeUtil.PlayFlat(catchClip, volume);

        Destroy(rat.gameObject);
        StartCoroutine(PopAndDie());
    }

    private IEnumerator PopAndDie()
    {
        const float duration = 0.25f;

        Vector3 start = transform.localScale;
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);

            transform.localScale = start * (1f + 0.6f * k);

            Color c = baseColor;
            c.a = 1f - k;
            sr.color = c;

            yield return null;
        }

        Destroy(gameObject);
    }

    private static Sprite GetDefaultTrapSprite()
    {
        if (defaultTrapSprite != null)
            return defaultTrapSprite;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        float outerR = size * 0.46f;
        float innerRingR = size * 0.36f;
        float coreR = size * 0.14f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                Color px = Color.clear;

                if (dist <= outerR)
                {
                    // Lingkaran luar tegas + isi semi-transparan + tanda silang tengah
                    bool isBorder = dist >= innerRingR;
                    bool isCore = dist <= coreR;
                    bool isCross = (Mathf.Abs(dx) <= 2.2f || Mathf.Abs(dy) <= 2.2f) && dist <= innerRingR * 0.85f;

                    if (isBorder || isCore || isCross)
                        px = Color.white;
                    else
                        px = new Color(1f, 1f, 1f, 0.28f);
                }

                tex.SetPixel(x, y, px);
            }
        }

        tex.Apply();
        defaultTrapSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return defaultTrapSprite;
    }
}
