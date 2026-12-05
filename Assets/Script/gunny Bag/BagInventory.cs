
using System.Collections.Generic;
using UnityEngine;

public class BagInventory : MonoBehaviour
{
    [Header("Bag Capacity")]
    public float maxWeight = 50f;

    [Header("Stored Items")]
    public List<BagItem> items = new List<BagItem>();

    public float CurrentWeight
    {
        get
        {
            float total = 0f;

            foreach (BagItem item in items)
            {
                total += item.TotalWeight;
            }

            return total;
        }
    }

    public float RemainingCapacity
    {
        get
        {
            return Mathf.Max(0f, maxWeight - CurrentWeight);
        }
    }

    public float WeightPercentage
    {
        get
        {
            if (maxWeight <= 0f) return 1f;

            return Mathf.Clamp01(CurrentWeight / maxWeight);
        }
    }

    // Returns the number of items successfully added.
    public int AddItem(string itemName, int amount,
                       float unitWeight = 1f)
    {
        if (string.IsNullOrWhiteSpace(itemName) ||
            amount <= 0 || unitWeight <= 0f)
        {
            return 0;
        }

        int acceptedAmount = Mathf.Min(
            amount,
            Mathf.FloorToInt(
                (RemainingCapacity + 0.0001f) / unitWeight
            )
        );

        if (acceptedAmount <= 0)
        {
            Debug.Log("Gunny Bag is full!");
            return 0;
        }

        BagItem existing = items.Find(
            item => item.itemName == itemName
        );

        if (existing != null)
        {
            // Prevent mixing items with different unit weights.
            if (!Mathf.Approximately(
                existing.unitWeight, unitWeight))
            {
                Debug.LogError(
                    "Item weight mismatch: " + itemName
                );
                return 0;
            }

            existing.amount += acceptedAmount;
        }
        else
        {
            items.Add(
                new BagItem(itemName, acceptedAmount, unitWeight)
            );
        }

        Debug.Log(
            "Added " + acceptedAmount + " " + itemName +
            ". Current weight: " + CurrentWeight +
            "/" + maxWeight + " kg"
        );

        if (acceptedAmount < amount)
        {
            Debug.Log(
                "Only " + acceptedAmount +
                " items fitted. " +
                (amount - acceptedAmount) +
                " items were not collected."
            );
        }

        return acceptedAmount;
    }

    // Checks whether ALL contents of another bag fit.
    public bool CanFitAll(List<BagItem> incomingItems)
    {
        float incomingWeight = 0f;

        foreach (BagItem item in incomingItems)
        {
            if (item == null || item.amount <= 0 ||
                item.unitWeight <= 0f)
            {
                return false;
            }

            BagItem existing = items.Find(
                x => x.itemName == item.itemName
            );

            if (existing != null &&
                !Mathf.Approximately(
                    existing.unitWeight, item.unitWeight))
            {
                return false;
            }

            incomingWeight += item.TotalWeight;
        }

        return incomingWeight <= RemainingCapacity + 0.0001f;
    }

    public bool AddAllItems(List<BagItem> incomingItems)
    {
        if (!CanFitAll(incomingItems))
        {
            Debug.Log("Not enough space to collect this bag!");
            return false;
        }

        foreach (BagItem item in incomingItems)
        {
            AddItem(item.itemName, item.amount, item.unitWeight);
        }

        return true;
    }

    public void ShowItems()
    {
        Debug.Log("----- GUNNY BAG CONTENTS -----");

        foreach (BagItem item in items)
        {
            Debug.Log(
                item.itemName + " x" + item.amount +
                " = " + item.TotalWeight + " kg"
            );
        }

        Debug.Log(
            "Total Weight: " + CurrentWeight +
            "/" + maxWeight + " kg"
        );
    }
    public void ClearAllItems()
{
    items.Clear();
}
}
