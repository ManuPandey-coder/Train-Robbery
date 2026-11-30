using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public sealed class PlayerWallet : MonoBehaviour
{
    private const string SaveKey = "neo.shop.progress";
    [SerializeField, Min(0)] private int startingCash = 5000;
    [SerializeField] private bool saveProgress = true;
    [Serializable] private sealed class Progress { public int cash; public List<string> purchases = new List<string>(); }
    private Progress progress;
    public int Balance => progress != null ? progress.cash : startingCash;
    public event Action Changed;
    private void Awake() => Load();
    public bool Owns(string itemId) => progress != null && progress.purchases.Contains(itemId);
    public void Load()
    {
        progress = saveProgress && PlayerPrefs.HasKey(SaveKey) ? JsonUtility.FromJson<Progress>(PlayerPrefs.GetString(SaveKey)) : null;
        if(progress == null) progress = new Progress { cash = startingCash };
        if(progress.purchases == null) progress.purchases = new List<string>();
        progress.cash = Mathf.Max(0, progress.cash);
        Changed?.Invoke();
    }
    public bool TryPurchase(int cost, IReadOnlyList<string> itemIds)
    {
        if(progress == null) Load();
        if(cost < 0 || cost > progress.cash || itemIds == null || itemIds.Count == 0) return false;
        foreach(string id in itemIds) if(string.IsNullOrEmpty(id) || Owns(id)) return false;
        progress.cash -= cost;
        foreach(string id in itemIds) progress.purchases.Add(id);
        Save(); Changed?.Invoke(); return true;
    }
    public void AddCash(int amount)
    {
        if(amount <= 0) return;
        if(progress == null) Load();
        progress.cash = (int)Math.Min(int.MaxValue, (long)progress.cash + amount);
        Save(); Changed?.Invoke();
    }
    private void Save()
    {
        if(!saveProgress) return;
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(progress)); PlayerPrefs.Save();
    }
    [ContextMenu("Reset Shop Progress")]
    public void ResetProgress() { PlayerPrefs.DeleteKey(SaveKey); PlayerPrefs.Save(); Load(); }
}
