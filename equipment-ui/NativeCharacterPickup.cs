using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SultanEquipment;

internal sealed class NativeCharacterPickup : IDisposable
{
    private readonly Action _changed;
    private CardController? _card;
    private PointerEventData? _pointer;
    private int _startedFrame;
    private bool? _wasValid;
    public bool IsDragging => _card != null;

    public NativeCharacterPickup(Action changed) => _changed = changed;

    public bool TryPickup(int uid)
    {
        var pool = GameApplication.datapool;
        var controller = GameController.Inst;
        if (IsDragging || pool?.player == null || !pool.global.inGame ||
            controller == null || controller.CurrentDrag != null || EventSystem.current == null) return false;
        var card = EquipmentInventory.Characters(pool.player).FirstOrDefault(item => item.uid == uid);
        if (card == null || CharacterRoster.IsLocked(pool.player, uid)) return false;
        if (!card.IsCurrentHandCard())
        {
            var bag = controller.GetBagToggle(card.bag);
            if (bag != null) bag.isOn = true;
            controller.UpdateHandCards();
        }
        var native = card.SafeGetController();
        if (native == null)
        {
            controller.UpdateHandCards();
            native = card.SafeGetController();
        }
        if (native == null || CharacterRoster.IsLocked(pool.player, uid) ||
            native.slot?.CanMove(card) == false) return false;
        var position = Mouse.current?.position.ReadValue() ?? native.ScreenPos;
        _pointer = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left, pointerId = -1,
            position = position, pressPosition = position, pointerDrag = native.gameObject,
            pointerPressRaycast = new RaycastResult
            {
                module = native.GetComponentInParent<Canvas>()?.GetComponent<GraphicRaycaster>(),
            },
            eligibleForClick = false, dragging = true,
        };
        _card = native;
        _wasValid = native.isValid;
        _startedFrame = Time.frameCount;
        try
        {
            controller.HideCardInfo();
            // Pool filtering can disable native pointer input without locking the model.
            native.SetValid(true);
            native.OnBeginDrag(_pointer);
            if (controller.CurrentDrag?.uid != uid) { Cancel(); return false; }
            native.offset = Vector3.zero;
            native.OnDrag(_pointer);
            return true;
        }
        catch { Cancel(); throw; }
    }

    public void Tick()
    {
        if (!IsDragging) return;
        if (GameApplication.datapool?.global.inGame != true || GameController.Inst == null ||
            !Application.isFocused || (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false) ||
            (Mouse.current?.rightButton.wasPressedThisFrame ?? false))
        { Cancel(); return; }
        var mouse = Mouse.current;
        if (mouse == null) { Cancel(); return; }
        if (Time.frameCount <= _startedFrame) return;
        _pointer!.delta = mouse.position.ReadValue() - _pointer.position;
        _pointer.position = mouse.position.ReadValue();
        try
        {
            _card!.OnDrag(_pointer);
            if (mouse.leftButton.isPressed) return;
            ReleasePointer(_card, _pointer);
            var hits = new Il2CppSystem.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(_pointer, hits);
            if (hits.Count > 0)
            {
                _pointer.pointerCurrentRaycast = hits[0];
                var target = ExecuteEvents.GetEventHandler<IDropHandler>(hits[0].gameObject);
                if (target != null) ExecuteEvents.Execute(target, _pointer, ExecuteEvents.dropHandler);
            }
            Cancel();
        }
        catch { Cancel(); throw; }
    }

    private void ReleasePointer(CardController card, PointerEventData? pointer)
    {
        if (!card.dragProcessed) return;
        // CardReleased is emitted by pointer-up, not end-drag; it restores the whole hand.
        card.OnPointerUp(pointer);
        _wasValid = null;
    }

    public void Cancel()
    {
        var card = _card;
        var pointer = _pointer;
        _card = null; _pointer = null;
        if (card == null) return;
        try { ReleasePointer(card, pointer); }
        finally
        {
            try { card.OnEndDrag(pointer); }
            finally
            {
                try { if (_wasValid.HasValue) card.SetValid(_wasValid.Value); }
                finally { _changed(); }
            }
        }
    }

    public void Dispose() => Cancel();
}
