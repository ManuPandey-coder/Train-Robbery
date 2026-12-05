
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class ThrowItem : MonoBehaviour
{
    [Header("Throw Settings")]
    [SerializeField] private float lightItemForce = 12f;
    [SerializeField] private float minimumForce = 3f;
    [SerializeField] private float upwardForce = 2f;
    [SerializeField] private float referenceWeight = 5f;

    [Header("Input Settings")]
    [SerializeField] private Key throwKey = Key.G;

    private Rigidbody rb;
    private DroppedBag droppedBag;
    private bool hasBeenThrown;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        droppedBag = GetComponent<DroppedBag>();
    }

    private void Update()
    {
        if (hasBeenThrown || Keyboard.current == null)
            return;

        if (Keyboard.current[throwKey].wasPressedThisFrame)
        {
            ThrowBag();
        }
    }

    public void ThrowBag()
    {
        if (hasBeenThrown || rb == null)
            return;

        Camera playerCamera = Camera.main;

        if (playerCamera == null)
            return;

        float totalWeight = 0f;

        if (droppedBag != null)
        {
            foreach (BagItem item in droppedBag.contents)
            {
                if (item != null)
                    totalWeight += item.TotalWeight;
            }
        }

        totalWeight = Mathf.Max(totalWeight, 0.5f);

        float force = Mathf.Clamp(
            lightItemForce * referenceWeight / totalWeight,
            minimumForce,
            lightItemForce
        );

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        Vector3 direction = playerCamera.transform.forward;

        rb.AddForce(
            direction * force + Vector3.up * upwardForce,
            ForceMode.Impulse
        );

        hasBeenThrown = true;
    }
}
