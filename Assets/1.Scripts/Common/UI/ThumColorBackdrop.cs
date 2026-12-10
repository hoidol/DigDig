using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// (2026-12-10 사용자) 초상화 카드 색 자동 맞춤: 그림(thumImage)의 대표색으로 카드 바탕·뒤 빛·테두리 색을 바꿈
//   용사 정보 창 HeroCard · 미니언 정보 창 MinionCard (빛 Glow·그림자 Shadow 오브젝트는 씬에 있음, 메뉴 Tools/UI/Add Thum Color Backdrop To Info Canvases)
//   대표색 = 그림을 32x32로 줄여 채도 높은 픽셀 위주 평균 (그림 파일 Read/Write 필요 없음, 그림마다 한 번 계산해 기억)
//   그림이 바뀌면(LateUpdate에서 확인) 다시 칠함. 잠김(검은 실루엣) 그림이면 회색
//   [ExecuteAlways] = 에디터에서도 그림을 바꾸면 바로 색이 바뀜
[ExecuteAlways]
public class ThumColorBackdrop : MonoBehaviour
{
    public Image thumImage;
    [Tooltip("카드 바탕 (어둡게)")] public Image backImage;
    [Tooltip("그림 뒤 빛")] public Image glowImage;
    [Tooltip("테두리 (중간 밝기)")] public Image[] borderImages;
    [Tooltip("밝은 선")] public Image[] highlightImages;
    [Range(0f, 1f)] public float glowAlpha = 0.6f;

    static readonly Dictionary<Sprite, Color> cache = new();
    static readonly Color GRAY = new(0.5f, 0.5f, 0.52f, 1f);

    Sprite lastSprite;
    Color lastThumColor;
    bool painted;

    void OnEnable()
    {
        painted = false;
        Refresh();
    }

    void LateUpdate()
    {
        if (thumImage != null && (!painted || thumImage.sprite != lastSprite || thumImage.color != lastThumColor))
            Refresh();
    }

    public void Refresh()
    {
        if (thumImage == null)
            return;
        painted = true;
        lastSprite = thumImage.sprite;
        lastThumColor = thumImage.color;

        bool silhouette = lastThumColor.maxColorComponent < 0.35f; // (2026-12-10) 검은 실루엣(정보 창 잠김) + 상점 잠김 색(0.25,0.25,0.3) = 회색 카드
        Color key = silhouette || lastSprite == null ? GRAY : GetKeyColor(lastSprite);
        Color.RGBToHSV(key, out float h, out float s, out _);
        s = silhouette ? 0f : Mathf.Clamp(s, 0.35f, 0.85f);

        if (backImage != null)
            backImage.color = Color.HSVToRGB(h, s * 0.6f, 0.32f);
        if (glowImage != null)
        {
            Color g = Color.HSVToRGB(h, s * 0.75f, 1f);
            g.a = glowAlpha;
            glowImage.color = g;
        }
        if (borderImages != null)
            foreach (Image img in borderImages)
                if (img != null)
                    img.color = Color.HSVToRGB(h, s * 0.75f, 0.62f);
        if (highlightImages != null)
            foreach (Image img in highlightImages)
                if (img != null)
                    img.color = Color.HSVToRGB(h, s * 0.35f, 1f);
    }

    // 그림 대표색: 32x32로 줄여 읽고, 진하고(채도) 보이는(알파) 픽셀일수록 크게 반영
    public static Color GetKeyColor(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null)
            return GRAY;
        if (cache.TryGetValue(sprite, out Color cached))
            return cached;

        const int N = 32;
        Texture2D tex = sprite.texture;
        Rect r = sprite.textureRect;
        var rt = RenderTexture.GetTemporary(N, N, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(tex, rt, new Vector2(r.width / tex.width, r.height / tex.height), new Vector2(r.x / tex.width, r.y / tex.height));
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var read = new Texture2D(N, N, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, N, N), 0, 0);
        read.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        Vector3 sum = Vector3.zero;
        float wSum = 0f;
        foreach (Color32 p in read.GetPixels32())
        {
            if (p.a < 128)
                continue;
            Color c = p;
            Color.RGBToHSV(c, out _, out float s, out float v);
            if (v < 0.15f)
                continue; // 외곽선(검정) 제외
            float w = (s * s + 0.02f) * v;
            sum += new Vector3(c.r, c.g, c.b) * w;
            wSum += w;
        }
        if (Application.isPlaying)
            Destroy(read);
        else
            DestroyImmediate(read);

        Color result = wSum > 0f ? new Color(sum.x / wSum, sum.y / wSum, sum.z / wSum, 1f) : GRAY;
        cache[sprite] = result;
        return result;
    }
}
