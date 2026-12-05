
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CargoSalePlatform : MonoBehaviour
{
    [Header("Platform")]
    [SerializeField] private Transform surface;
    [SerializeField] private Vector2 platformSize = new Vector2(3f, 2.5f);
    [SerializeField, Min(1f)] private float interactionReach = 3.5f;

    [Header("UI")]
    [SerializeField] private TMP_Text readout;

    [Header("Bag Selling")]
    [SerializeField] private BagInventory bagInventory;
    [SerializeField] private PlayerWallet playerWallet;
    [SerializeField] private List<BagItemSalePrice> itemPrices =
        new List<BagItemSalePrice>();

    public static CargoSalePlatform Instance { get; private set; }

    public Vector3 SurfacePosition =>
        surface != null ? surface.position : transform.position;

    private float nextRefresh;

    public bool IsNear(Vector3 position) =>
        Vector3.Distance(position, SurfacePosition + Vector3.up * .65f)
        <= interactionReach;

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        if (bagInventory == null)
            bagInventory = FindFirstObjectByType<BagInventory>();

        if (playerWallet == null)
            playerWallet = FindFirstObjectByType<PlayerWallet>();
    }

    public List<TrainCargo> CargoOnPlatform()
    {
        var result = new List<TrainCargo>();
        Vector3 center = SurfacePosition;

        foreach (var collider in Physics.OverlapBox(
            center + Vector3.up * .6f,
            new Vector3(platformSize.x * .5f, .7f, platformSize.y * .5f),
            Quaternion.identity,
            ~0,
            QueryTriggerInteraction.Ignore))
        {
            var cargo = collider.GetComponentInParent<TrainCargo>();

            if (cargo == null || cargo.Sold ||
                cargo.IsParkedOnTrain || result.Contains(cargo))
                continue;

            var item = cargo.GetComponent<CarryableItem>();

            if (item == null || item.Holder != null)
                continue;

            Bounds bounds = item.WorldBounds;
            Vector3 offset = bounds.center - center;

            if (Mathf.Abs(offset.x) > platformSize.x * .5f ||
                Mathf.Abs(offset.z) > platformSize.y * .5f ||
                bounds.min.y < center.y - .06f ||
                bounds.min.y > center.y + .15f)
                continue;

            result.Add(cargo);
        }

        return result;
    }

    private int GetItemPrice(string itemName)
    {
        foreach (var entry in itemPrices)
        {
            if (entry.itemName.Equals(
                itemName,
                System.StringComparison.OrdinalIgnoreCase))
                return entry.salePrice;
        }

        return 0;
    }

    private int GetBagTotal()
    {
        if (bagInventory == null)
            return 0;

        int total = 0;

        foreach (BagItem item in bagInventory.items)
        {
            if (item == null)
                continue;

            total += GetItemPrice(item.itemName) * item.amount;
        }

        return total;
    }

    private string GetBagDetails()
    {
        if (bagInventory == null || bagInventory.items.Count == 0)
            return "GUNNY BAG: EMPTY";

        StringBuilder text = new StringBuilder();
        text.AppendLine("GUNNY BAG CONTENTS");

        foreach (BagItem item in bagInventory.items)
        {
            if (item == null)
                continue;

            int price = GetItemPrice(item.itemName);
            int value = price * item.amount;

            text.AppendLine(
                item.itemName + " x" + item.amount +
                "   /   $" + value);
        }

        text.AppendLine("BAG TOTAL: $" + GetBagTotal());

        return text.ToString();
    }

    public int Total
    {
        get
        {
            int total = GetBagTotal();

            foreach (var cargo in CargoOnPlatform())
                total += cargo.SaleValue;

            return total;
        }
    }

    public bool PlaceCarried(ObjectCarryController holder)
    {
        if (holder == null || !holder.IsHolding ||
            holder.HeldItem.GetComponent<TrainCargo>() == null ||
            !IsNear(holder.GetComponent<PlayerController>().CameraAnchorPosition))
            return false;

        var body = holder.HeldItem.Body;
        var bounds = holder.HeldItem.WorldBounds;

        int count = CargoOnPlatform().Count;

        if (count >= 6)
            return false;

        Vector3 offset = new Vector3(
            (count % 3 - 1) * .7f,
            0,
            ((count / 3) % 2 - .5f) * .75f);

        holder.ReleaseAt(
            SurfacePosition + offset +
            Vector3.up * (bounds.extents.y + .025f));

        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;

        return true;
    }

    public int SellAll(PlayerWallet wallet, Vector3 collectorPosition)
    {
        if (wallet == null || MenuManager.BlocksGameplay ||
            !IsNear(collectorPosition))
            return 0;

        int total = 0;

        // Sell physical cargo.
        foreach (var cargo in CargoOnPlatform())
        {
            if (cargo.MarkSold())
                total += cargo.SaleValue;
        }

        // Sell all Gunny Bag contents.
        if (bagInventory != null)
        {
            total += GetBagTotal();

            if (bagInventory.items.Count > 0)
                bagInventory.ClearAllItems();
        }

        if (total > 0)
            wallet.AddCash(total);

        RefreshReadout();

        return total;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefresh)
            return;

        nextRefresh = Time.unscaledTime + .2f;
        RefreshReadout();
    }

    private void RefreshReadout()
    {
        if (readout == null)
            return;

        var crates = CargoOnPlatform();
        int cargoTotal = 0;

        foreach (var cargo in crates)
            cargoTotal += cargo.SaleValue;

        readout.text =
            "CARGO BUYER\n" +
            crates.Count + " BOX" +
            (crates.Count == 1 ? "" : "ES") +
            "   /   $" + cargoTotal +
            "\n\n" +
            GetBagDetails() +
            "\nTOTAL: $" + Total +
            "\nPLACE BOXES HERE OR SELL BAG CONTENTS";
    }
}
