using UnityEngine;
using Object = UnityEngine.Object;

namespace SultanEquipment;

public sealed class EquipmentIcons : IDisposable
{
    private readonly Dictionary<string, Sprite> _sprites = new();
    private readonly Dictionary<string, Sprite> _nativeSprites = new();
    private static readonly (string Kind, string Word)[] Animals =
    {
        ("rhino", "犀牛"), ("crocodile", "鳄鱼"),
        ("donkey", "驴"), ("antelope", "羚羊"),
        ("bull", "牛"), ("rooster", "公鸡"), ("rooster", "雄鸡"),
        ("horse", "马"), ("lion", "狮"),
        ("wolf", "狼"), ("cat", "猫"),
        ("dog", "狗"), ("dog", "犬"), ("bird", "鸟"),
    };

    public static string Kind(Card card)
    {
        if (card.HasTag("animal")) return AnimalKind(card.id, card.data.name ?? "", card.data.text ?? "");
        return card.HasTag("bow") ? "bow" : card.HasTag("weapon") ? "weapon" :
            card.HasTag("cloth") ? "cloth" : card.HasTag("jewel") ? "jewel" : "accessory";
    }

    internal static string AnimalKind(int id, string name, string description)
    {
        // Native names and identities remain stable when the player renames a card.
        if (id == 2000461) return "cat";
        if (id == 2000337) return "horse";
        foreach (var (kind, word) in Animals)
            if (name.Contains(word)) return kind;
        foreach (var (kind, word) in Animals)
            if (kind != "horse" && description.Contains(word)) return kind;
        if (new[] { "骏马", "宝马", "马匹", "匹马" }.Any(description.Contains)) return "horse";
        return "animal";
    }

    public Sprite Get(string kind)
    {
        var type = kind == "bow" ? "weapon" : kind;
        if (type is "weapon" or "cloth" or "accessory" or "jewel")
        {
            if (_nativeSprites.TryGetValue(type, out var native)) return native;
            var slots = GameController.Inst.CardInfoPanelPrefab
                .GetComponentInChildren<CardInfoNewController>(true).EquipSlotPrefab
                .GetComponent<CardEquipSlotController>();
            if (!slots.Types.TryGetValue(type, out var sprites) || sprites == null ||
                sprites.Length < 2 || sprites[1] == null)
                throw new InvalidOperationException($"Waiting for the game's {type} equipment icon.");
            return _nativeSprites[type] = sprites[1];
        }
        if (_sprites.TryGetValue(kind, out var cached)) return cached;
        var drawing = new Drawing();
        drawing.Draw(kind);
        var texture = new Texture2D(48, 48, TextureFormat.RGBA32, false)
        {
            name = "EquipmentIcon-" + kind, filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
        };
        var pixels = new Color32[48 * 48];
        for (var y = 0; y < 48; y++)
            for (var x = 0; x < 48; x++)
                pixels[(47 - y) * 48 + x] = new Color32(255, 255, 255,
                    (byte)Mathf.RoundToInt(255 * drawing.Alpha(x, y)));
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 48, 48), new Vector2(0.5f, 0.5f), 48);
        sprite.name = "EquipmentIcon-" + kind;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return _sprites[kind] = sprite;
    }

    public void Dispose()
    {
        foreach (var sprite in _sprites.Values)
        {
            Object.Destroy(sprite.texture);
            Object.Destroy(sprite);
        }
        _sprites.Clear();
        // Native sprites belong to the game; only release our references.
        _nativeSprites.Clear();
    }

    private sealed class Drawing
    {
        private readonly bool[] _pixels = new bool[96 * 96];
        public float Alpha(int x, int y) =>
            (_pixels[y * 192 + x * 2] ? 0.25f : 0) +
            (_pixels[y * 192 + x * 2 + 1] ? 0.25f : 0) +
            (_pixels[y * 192 + 96 + x * 2] ? 0.25f : 0) +
            (_pixels[y * 192 + 96 + x * 2 + 1] ? 0.25f : 0);

        private void Shape(Func<float, float, bool> contains, bool fill = true)
        {
            for (var y = 0; y < 96; y++)
                for (var x = 0; x < 96; x++)
                    if (contains((x + 0.5f) / 4, (y + 0.5f) / 4)) _pixels[y * 96 + x] = fill;
        }
        private void E(float x, float y, float rx, float ry, bool fill = true) =>
            Shape((px, py) => (px - x) * (px - x) / (rx * rx) + (py - y) * (py - y) / (ry * ry) <= 1, fill);
        private void P(params (float X, float Y)[] points) => Shape((x, y) =>
        {
            var inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                if ((points[i].Y > y) != (points[j].Y > y) &&
                    x < (points[j].X - points[i].X) * (y - points[i].Y) /
                        (points[j].Y - points[i].Y) + points[i].X) inside = !inside;
            return inside;
        });
        private void L(float x1, float y1, float x2, float y2, float width = 1.7f)
        {
            var dx = x2 - x1; var dy = y2 - y1;
            Shape((x, y) =>
            {
                var t = Math.Clamp(((x - x1) * dx + (y - y1) * dy) / (dx * dx + dy * dy), 0, 1);
                var sx = x - x1 - t * dx; var sy = y - y1 - t * dy;
                return sx * sx + sy * sy <= width * width / 4;
            });
        }
        private void Eyes(float y = 12)
        { E(8.5f, y, 1, 1, false); E(15.5f, y, 1, 1, false); }

        public void Draw(string kind)
        {
            switch (kind)
            {
                case "cat":
                    P((4, 11), (3, 3), (9, 7), (15, 7), (21, 3), (20, 11));
                    E(12, 13, 8, 7); Eyes(); E(12, 15, 1.2f, 0.8f, false);
                    L(2, 14, 6, 15, 1); L(2, 17, 6, 16, 1);
                    L(18, 15, 22, 14, 1); L(18, 16, 22, 17, 1); break;
                case "horse":
                case "donkey":
                    P((8, 22), (9, 13), (4, 12), (3, 9), (7, 6), (12, 5), (17, 8), (20, 15), (20, 22));
                    P((10, 7), (10, kind == "donkey" ? 1 : 3), (13, 2), (14, 7));
                    P((15, 8), (16, kind == "donkey" ? 1 : 3), (18, 4), (18, 11));
                    E(8, 9, 0.9f, 0.9f, false);
                    L(13, 10, 17, 18, 1); break;
                case "rhino":
                    E(10, 13, 8, 5); E(18, 14, 4, 3);
                    P((19, 12), (21, 5), (23, 15)); P((15, 10), (16, 7), (18, 11));
                    L(4, 15, 4, 21, 3); L(9, 16, 9, 21, 3); L(15, 16, 15, 21, 3);
                    E(19, 13, 0.7f, 0.7f, false); break;
                case "lion":
                    P((12, 1), (16, 3), (21, 3), (21, 8), (23, 12), (21, 17), (20, 21),
                        (15, 21), (12, 23), (8, 21), (3, 21), (3, 17), (1, 12), (3, 7), (3, 3), (8, 3));
                    E(12, 12, 7, 8, false); E(12, 12, 5.7f, 6.7f);
                    Eyes(10); E(12, 14, 1.3f, 1, false); break;
                case "dog":
                    E(12, 13, 6.5f, 8);
                    P((7, 5), (3, 6), (1, 15), (5, 17), (7, 10));
                    P((17, 5), (21, 6), (23, 15), (19, 17), (17, 10));
                    Eyes(); E(12, 16, 1.7f, 1.2f, false); break;
                case "wolf":
                    P((4, 3), (10, 7), (14, 7), (20, 3), (20, 14), (12, 22), (4, 14));
                    Eyes(11); E(12, 18, 1.4f, 1, false); break;
                case "antelope":
                    L(8, 8, 5, 2, 1.6f); L(16, 8, 19, 2, 1.6f);
                    P((6, 7), (1, 7), (6, 12), (9, 20), (15, 20), (18, 12), (23, 7), (18, 7));
                    Eyes(12); E(12, 18, 1.2f, 1, false); break;
                case "bull":
                    L(5, 10, 2, 7, 2.7f); L(2, 7, 3, 3, 2);
                    L(19, 10, 22, 7, 2.7f); L(22, 7, 21, 3, 2);
                    P((6, 7), (18, 7), (19, 14), (16, 21), (8, 21), (5, 14));
                    Eyes(); E(12, 18, 4, 2, false); break;
                case "crocodile":
                    P((1, 8), (4, 6), (8, 8), (10, 6), (13, 9), (22, 10), (23, 13),
                        (15, 14), (23, 16), (22, 18), (10, 16), (5, 18), (1, 16));
                    E(14, 11, 1, 1, false); L(5, 16, 4, 21, 2); break;
                case "bird":
                case "rooster":
                    E(11, 14, 7, 6); E(16, 7, 3.5f, 4);
                    P((18, 6), (23, 8), (18, 9)); P((7, 13), (1, 7), (2, 18), (6, 18));
                    L(10, 18, 9, 22, 1.5f); L(14, 18, 15, 22, 1.5f);
                    E(17, 6, 0.7f, 0.7f, false); E(11, 14, 4, 2, false);
                    if (kind == "rooster") { E(13, 3, 1.6f, 2); E(16, 2, 1.6f, 2); E(19, 3, 1.6f, 2); }
                    break;
                default:
                    E(12, 16, 6, 5); E(4, 9, 2.5f, 3); E(9, 5, 2.5f, 3);
                    E(15, 5, 2.5f, 3); E(20, 9, 2.5f, 3); break;
            }
        }
    }
}
