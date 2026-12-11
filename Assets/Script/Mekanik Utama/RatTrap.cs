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

    private float radius = 0.7f;
    private float lifetime = 25f;
    private AudioClip catchClip;
    private float volume = 0.9f;

    private SpriteRenderer sr;
    private Color baseColor;
    private float age;
    private float scanTimer;
    private bool used;

    public void Setup(
        float trapRadius, float trapLifetime, Sprite sprite, Color color,
        AudioClip caughtClip, float sfxVolume, string sortingLayer, int order)
    {
        radius = trapRadius;
        lifetime = trapLifetime;
        catchClip = caughtClip;
        volume = sfxVolume;

        sr = gameObject.AddComponent<SpriteRenderer>();

        if (!string.IsNullOrEmpty(sortingLayer))
            sr.sortingLayerName = sortingLayer;

        sr.sortingOrder = order;

        if (sprite != null)
        {
            sr.sprite = sprite;
            transform.localScale = Vector3.one;
        }
        else
        {
            sr.sprite = RuntimeUtil.Circle();
            transform.localScale = Vector3.one * radius * 1.6f;
        }

        sr.color = color;
        baseColor = color;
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
}