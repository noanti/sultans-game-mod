using UnityEngine;
using UnityEngine.UI;

namespace SultanEquipment;

internal sealed class NativeOverviewSkin
{
    private readonly Sprite _background;
    public Sprite CloseBackground { get; }
    public Sprite CloseIcon { get; }
    public Sprite Divider { get; }

    public NativeOverviewSkin()
    {
        var window = GameController.Inst.CardInfoPanelPrefab.transform.Find("CardInfoNew");
        var close = window.Find("Close");
        CloseBackground = close.GetComponent<Image>().sprite;
        CloseIcon = close.Find("Image").GetComponent<Image>().sprite;
        Divider = window.Find("TagInfo/StateBar/Left").GetComponent<Image>().sprite;
        _background = Resources.FindObjectsOfTypeAll<Image>()
            .First(image => image.name == "KeyMapKeyboard" && image.transform.parent?.name == "Group2" &&
                image.sprite != null).sprite;
    }

    public void Paint(RectTransform rect, float borderScale = 6)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = _background;
        image.color = Color.white;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = borderScale;
    }
}
