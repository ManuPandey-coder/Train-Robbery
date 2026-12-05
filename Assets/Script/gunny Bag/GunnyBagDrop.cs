
using UnityEngine;
using UnityEngine.InputSystem;

public class GunnyBagDrop : MonoBehaviour
{
    [Header("Bag Settings")]
    public GameObject gunnyBagPrefab;
    public Transform dropPoint;

    [Header("References")]
    public BagInventory bagInventory;

    [Header("Drop Settings")]
    public float dropForce = 2f;

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.bKey.wasPressedThisFrame)
        {
            DropBag();
        }
    }

    public void DropBag()
    {
        if (bagInventory == null || gunnyBagPrefab == null)
        {
            Debug.LogError("Missing Gunny Bag references!");
            return;
        }

        if (bagInventory.items.Count == 0)
        {
            Debug.Log("Your Gunny Bag is empty!");
            return;
        }

        Vector3 position = dropPoint != null
            ? dropPoint.position
            : transform.position + transform.forward * 1.5f;

        Quaternion rotation = dropPoint != null
            ? dropPoint.rotation
            : Quaternion.identity;

        GameObject droppedObject = Instantiate(
            gunnyBagPrefab, position, rotation
        );

        DroppedBag droppedBag =
            droppedObject.GetComponent<DroppedBag>();

        if (droppedBag == null)
        {
            Debug.LogError("DroppedBag script is missing!");
            Destroy(droppedObject);
            return;
        }

        droppedBag.SetContents(bagInventory.items);

        bagInventory.items.Clear();

        Rigidbody rb = droppedObject.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.AddForce(
                transform.forward * dropForce,
                ForceMode.Impulse
            );
        }

        Debug.Log("Gunny Bag dropped successfully!");
    }
}
