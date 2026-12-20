using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Shared hover/press/punch scale state machine for interactive Settings & Main Menu controls.
/// Concrete subclasses retain their existing serialized fields for prefab/scene compatibility.
/// </summary>
public abstract class UIInteractiveButtonAnimator : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("Hover & Press Dynamics")]
    [SerializeField] protected float hoverScale = 1.10f;
    [SerializeField] protected float pressScale = 0.88f;
    [SerializeField] protected float animSpeed = 14f;

    protected Vector3 baseScale = Vector3.one;
    protected Vector3 targetScale = Vector3.one;
    protected bool isHovered;
    protected bool isPressed;
    protected Coroutine punchCoroutine;

    protected abstract Transform ScaledTarget { get; }
    protected virtual bool AllowsScaleLerp => punchCoroutine == null;
    protected virtual void OnHoverVisualChanged(bool hovered) { }

    protected void CacheBaseScale()
    {
        Transform t = ScaledTarget;
        baseScale = (t != null && t.localScale != Vector3.zero) ? t.localScale : Vector3.one;
        targetScale = baseScale;
    }

    protected void TickScaleLerp(float unscaledDt)
    {
        Transform t = ScaledTarget;
        if (t != null && AllowsScaleLerp)
            t.localScale = Vector3.Lerp(t.localScale, targetScale, unscaledDt * animSpeed);
    }

    public virtual void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        if (!isPressed && AllowsScaleLerp) targetScale = baseScale * hoverScale;
        OnHoverVisualChanged(true);
    }

    public virtual void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        if (!isPressed && AllowsScaleLerp) targetScale = baseScale;
        OnHoverVisualChanged(false);
    }

    public virtual void OnPointerDown(PointerEventData eventData)
    {
        if (RequireLeftButton && eventData.button != PointerEventData.InputButton.Left) return;
        isPressed = true;
        targetScale = baseScale * pressScale;
    }

    public virtual void OnPointerUp(PointerEventData eventData)
    {
        if (RequireLeftButton && eventData.button != PointerEventData.InputButton.Left) return;
        isPressed = false;
        targetScale = isHovered ? baseScale * hoverScale : baseScale;
    }

    protected virtual bool RequireLeftButton => true;

    protected void StartScalePunch(float duration, float punchScale, bool useDecay)
    {
        if (punchCoroutine != null) StopCoroutine(punchCoroutine);
        punchCoroutine = StartCoroutine(RoutineScalePunch(duration, punchScale, useDecay));
    }

    private IEnumerator RoutineScalePunch(float duration, float punchScale, bool useDecay)
    {
        Transform t = ScaledTarget;
        if (t == null) yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float p = elapsed / duration;
            float factor = useDecay
                ? 1f + Mathf.Sin(p * Mathf.PI) * (punchScale - 1f) * Mathf.Exp(-p * 2.5f)
                : 1f + Mathf.Sin(p * Mathf.PI) * (punchScale - 1f);
            t.localScale = baseScale * factor;
            yield return null;
        }

        t.localScale = targetScale;
        punchCoroutine = null;
    }

    protected static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }
}
