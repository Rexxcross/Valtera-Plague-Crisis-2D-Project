using UnityEngine;

/// <summary>
/// Utilitas kecil: sprite dan suara dibuat lewat kode agar tidak perlu aset tambahan.
/// </summary>
internal static class RuntimeUtil
{
    private static Sprite square;
    private static Sprite squareLeft;
    private static Sprite circle;

    public static Sprite Square()
    {
        if (square == null)
            square = MakeSquare(new Vector2(0.5f, 0.5f));

        return square;
    }

    /// <summary>Persegi dengan pivot di kiri, untuk bar yang mengisi ke kanan.</summary>
    public static Sprite SquareLeft()
    {
        if (squareLeft == null)
            squareLeft = MakeSquare(new Vector2(0f, 0.5f));

        return squareLeft;
    }

    /// <summary>Lingkaran putih berdiameter 1 unit.</summary>
    public static Sprite Circle()
    {
        if (circle != null)
            return circle;

        const int size = 64;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        float radius = size * 0.5f - 1f;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d));
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return circle;
    }

    private static Sprite MakeSquare(Vector2 pivot)
    {
        const int size = 4;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.white;

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), pivot, size);
    }

    /// <summary>Putar suara 2D (selalu terdengar jelas) tanpa perlu AudioSource di scene.</summary>
    public static void PlayFlat(AudioClip clip, float volume)
    {
        if (clip == null)
            return;

        GameObject go = new GameObject("OneShotSFX");

        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.clip = clip;
        src.volume = Mathf.Clamp01(volume);
        src.Play();

        UnityEngine.Object.Destroy(go, clip.length + 0.1f);
    }
}