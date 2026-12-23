using System;
using UnityEngine;

/// <summary>Koin dan upgrade perangkap. Disimpan di PlayerPrefs agar terbawa antar sektor.</summary>
public static class TrapProgress
{
    private const string CoinsKey = "Valtera.Coins";
    private const string UnlockedKey = "Valtera.Trap.Unlocked";
    private const string CountKey = "Valtera.Trap.CountLevel";
    private const string DurationKey = "Valtera.Trap.DurationLevel";

    public static event Action Changed;

    public static int Coins => PlayerPrefs.GetInt(CoinsKey, 0);
    public static bool Unlocked => PlayerPrefs.GetInt(UnlockedKey, 0) == 1;
    public static int CountLevel => PlayerPrefs.GetInt(CountKey, 0);
    public static int DurationLevel => PlayerPrefs.GetInt(DurationKey, 0);

    public static void AddCoins(int amount)
    {
        if (amount <= 0)
            return;

        PlayerPrefs.SetInt(CoinsKey, Coins + amount);
        Save();
    }

    public static bool TryUnlock(int price) => !Unlocked && TryBuy(UnlockedKey, 1, price);
    public static bool TryUpgradeCount(int price) => Unlocked && TryBuy(CountKey, CountLevel + 1, price);
    public static bool TryUpgradeDuration(int price) => Unlocked && TryBuy(DurationKey, DurationLevel + 1, price);

    /// <summary>Panggil saat pemain memulai game baru atau "Ulang dari Awal".</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(CoinsKey);
        PlayerPrefs.DeleteKey(UnlockedKey);
        PlayerPrefs.DeleteKey(CountKey);
        PlayerPrefs.DeleteKey(DurationKey);
        Save();
    }

    private static bool TryBuy(string key, int value, int price)
    {
        if (Coins < price)
            return false;

        PlayerPrefs.SetInt(CoinsKey, Coins - price);
        PlayerPrefs.SetInt(key, value);
        Save();
        return true;
    }

    private static void Save()
    {
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}