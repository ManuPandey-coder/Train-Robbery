
using System;

[Serializable]
public class BagItem
{
    public string itemName;
    public int amount;
    public float unitWeight;

    public BagItem(string name, int quantity, float weight)
    {
        itemName = name;
        amount = quantity;
        unitWeight = weight;
    }

    public float TotalWeight
    {
        get { return amount * unitWeight; }
    }
}
