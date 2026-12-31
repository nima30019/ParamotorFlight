using UnityEngine;
using UnityEngine.EventSystems;

public class ParamotorSteerButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private float direction = -1f; // -1 = Left/Down, +1 = Right/Up
    [SerializeField] private bool isThrottleButton = false;
    [SerializeField] private bool isVerticalButton = false;
    [SerializeField] private ParamotorController paramotorController;

    private bool isHeld;

    public void Configure(float dir, ParamotorController controller, bool throttle = false, bool vertical = false)
    {
        direction = dir;
        paramotorController = controller;
        isThrottleButton = throttle;
        isVerticalButton = vertical;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isHeld = true;
        Apply(true);
    }

    public void OnPointerUp(PointerEventData eventData) => Release();
    public void OnPointerExit(PointerEventData eventData) => Release();
    private void OnDisable() => Release();

    private void Apply(bool active)
    {
        if (paramotorController == null)
            paramotorController = FindFirstObjectByType<ParamotorController>();
        if (paramotorController == null)
            return;

        if (isThrottleButton)
            paramotorController.SetExternalThrottleInput(active ? 1f : 0f);
        else if (isVerticalButton)
            paramotorController.SetExternalVerticalInput(active ? direction : 0f);
        else
            paramotorController.SetExternalHorizontalInput(active ? direction : 0f);
    }

    private void Release()
    {
        if (!isHeld) return;
        isHeld = false;
        Apply(false);
    }
}
