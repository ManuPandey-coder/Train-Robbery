
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class DroppedBag : MonoBehaviour
{
    [Header("Bag Contents")]
    public List<BagItem> contents = new List<BagItem>();

    [Header("Pickup Settings")]
    public float pickupRange = 3f;

    private BagInventory playerInventory;
    private Transform player;

    public void SetContents(List<BagItem> source)
    {
        contents.Clear();

        foreach (BagItem item in source)
        {
            contents.Add(
                new BagItem(
                    item.itemName,
                    item.amount,
                    item.unitWeight
                )
            );
        }
    }

    private void Update()
    {
        if (player == null)
        {
            FindPlayer();
            return;
        }

        bool nearby =
            Vector3.Distance(player.position, transform.position)
            <= pickupRange;

        if (nearby &&
            Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            CollectBag();
        }
    }

    private void FindPlayer()
    {
        GameObject playerObject =
            GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;

            playerInventory =
                playerObject.GetComponent<BagInventory>();
        }
    }

    private void CollectBag()
    {
        if (playerInventory == null)
        {
            Debug.LogError("Player BagInventory not found!");
            return;
        }

        if (!playerInventory.CanFitAll(contents))
        {
            Debug.Log("Not enough capacity to collect this bag!");
            return;
        }

        if (playerInventory.AddAllItems(contents))
        {
            Debug.Log("Gunny Bag collected!");
            Destroy(gameObject);
        }
    }
}
