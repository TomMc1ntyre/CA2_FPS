using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameBehaviour : MonoBehaviour
{
    //Win Button
    public Button WinButton;
    //Loss Button (Chapter 9 loss condition)
    public Button LossButton;

    public int MaxItems = 4;
    //UI Textfields
    public TextMeshProUGUI HealthText, ItemText, ProgressText;
    
    private int _itemsCollected = 0;
    private int _playerHP = 10;

    //base Text of textfields
    private string _ItemBaseText;
    private string _HealthBaseText;

    public void Start()
    {

        _ItemBaseText = ItemText.text;
        UpdateText(ItemText, _ItemBaseText, _itemsCollected);
        _HealthBaseText = HealthText.text;
        UpdateText(HealthText, _HealthBaseText, _playerHP);
        
    }

    //accessing an setting private variable _itemsCollected via public variable Items and get and set methods.
    public int Items
    {
        get { return _itemsCollected; }
        set
        {
            //update private var via the value keyword
            _itemsCollected = value;
            Debug.LogFormat("Items collected: {0}", _itemsCollected);

            if ( _itemsCollected >= MaxItems )
             {
                //Win condition: show the win button and freeze the game
                WinButton.gameObject.SetActive(true);
                UpdateScene("You've found all the items!");
             } else
             {
                 ProgressText.text = "Items found. Only " + (MaxItems - _itemsCollected) +" left to go!";
             }

                 UpdateText(ItemText, _ItemBaseText, Items);
             
           
        }

    }

    //function that will get triggered from a button to restart the Game
    public void RestartScene()
    {
        SceneManager.LoadScene(0); // reload scene index 0
        Time.timeScale = 1f; // resume normal time
    }


    //accessing an setting private variable _playerHP via public variable Health and get and set methods.
    public int Health
    {
        get { return _playerHP; }
        set
        {
            //update private var via the value keyword
            _playerHP = value;
            UpdateText(HealthText, _HealthBaseText, Health);
            Debug.LogFormat("PlayerHealth: {0}", Health);

            //Chapter 9 loss condition: health reaches 0
            if (_playerHP <= 0)
            {
                LossButton.gameObject.SetActive(true);
                UpdateScene("You want another life with that?");
            }
            else
            {
                ProgressText.text = "Ouch... that's got to hurt.";
            }

        }

    }


    //Refactoring (DRY - Don't Repeat Yourself): the win and loss paths both
    //set the progress text and freeze the game, so that code lives here once
    public void UpdateScene(string updatedText)
    {
        ProgressText.text = updatedText;
        Time.timeScale = 0f; // freeze the game
    }

    //update the TextElements with baseText and new Value
    
    void UpdateText(TextMeshProUGUI whichText, string  baseText, int  value)
    {
        whichText.text = baseText + value;
    }
    
    
    /*
    public int HP
    {
        get { return _playerHP; }
        set
        {
            _playerHP = value;
            Debug.LogFormat("Lives: {0}", _playerHP);
        }

    }
    */
}

