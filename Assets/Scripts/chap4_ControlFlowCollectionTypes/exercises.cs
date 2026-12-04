
using System.Collections.Generic;
using UnityEngine;

public class exercises : MonoBehaviour
{
    public List<string> Inventory = new List<string>() { 
        "Sword",
        "Shield",
        "Potion" 
    };

    public int PlayerGold = 100;

    public Dictionary<string, int> Prices = new Dictionary<string, int>()
    {
        { "Potion", 25 },
        { "Sword", 120 },
        { "Shield", 80 },
        { "Map", 15 }
    };


    void Start()
    {
        exercise11_list();
        Debug.Log("=========");
        exercise12_Dictionary();   
    }

    public void exercise11_list()
    {
         Debug.Log("=====Exercise 11: Lists");
         Debug.Log(Inventory.Count);   // 3

         Inventory.Add("Map");
         Debug.Log(Inventory.Count);   // 4

         Inventory.Insert(0, "Torch");
         Debug.Log(Inventory.Count);   // 5

         Inventory.Remove("Potion");
         Debug.Log(Inventory.Count);   // 4

         Inventory.RemoveAt(1);
         Debug.Log(Inventory.Count);   // 3

         Debug.Log(Inventory[0]);      // Torch
         Debug.Log(Inventory[1]);      // Shield
         Debug.Log(Inventory[2]);      // Map


    }

    public void exercise12_Dictionary() {

        Debug.Log("Exercise 12");
        BuyItem("Potion");
        BuyItem("Honda Civic");
        BuyItem("Map");
        BuyItem("Map");
        BuyItem("Sword");
        printDictionary();
    }


    public void BuyItem(string item)
{
    if (!Prices.ContainsKey(item))
    {
        Debug.LogFormat("{0} is not sold here.", item);
    }
    else if (PlayerGold >= Prices[item])
    {
        PlayerGold -= Prices[item];
        Debug.LogFormat("Bought {0}. Gold left: {1}", item, PlayerGold);
    }
    else
    {
        Debug.LogFormat("Not enough gold for {0}.", item);
    }
}

    public void printDictionary()
{
        foreach (KeyValuePair<string, int> kvp in Prices) { 
            Debug.LogFormat("KVP: {0}, {1}", kvp.Key, kvp.Value);
        }
}
}



