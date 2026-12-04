using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// CA2: one game manager that controls the flow of the whole game in a single scene.
// Builds on the class GameBehaviour (Chapters 8 and 9):
//  - health and score are still private variables behind get/set properties
//  - the win and loss code still shares one method (DRY), now called SetState()
//  - Time.timeScale = 0 still freezes the game
//  - but now there are proper game states, and every menu is a UI panel in this scene.
public enum GameState { Start, Playing, Paused, GameOver, MissionComplete }

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }   // easy access from other scripts

    [Header("UI panels (one per game state)")]
    public GameObject StartPanel;
    public GameObject HelpPanel;
    public GameObject HUDPanel;
    public GameObject PausePanel;
    public GameObject GameOverPanel;
    public GameObject MissionCompletePanel;

    [Header("HUD text")]
    public TextMeshProUGUI HealthText;
    public TextMeshProUGUI AmmoText;
    public TextMeshProUGUI ObjectiveText;
    public TextMeshProUGUI ScoreText;
    public TextMeshProUGUI MessageText;
    public TextMeshProUGUI GameOverScoreText;
    public TextMeshProUGUI MissionScoreText;
    public Image HealthBarFill;
    public Image DamageFlash;               // red screen flash when the player is hit

    [Header("Player")]
    public int MaxHealth = 100;

    [Header("Audio (optional)")]
    public AudioClip PlayerHurtSound;
    public AudioClip MissionCompleteSound;
    public AudioClip GameOverSound;
    public AudioClip ButtonSound;

    public GameState State { get; private set; }

    private int _playerHP;
    private int _score;
    private int _kills;
    private float _startTime;
    private AudioSource _audio;
    private static bool _skipStartMenu;     // "Restart" goes straight back into the game

    // ---------- get / set properties (same idea as GameBehaviour in class) ----------
    public int Health
    {
        get { return _playerHP; }
        private set
        {
            _playerHP = Mathf.Clamp(value, 0, MaxHealth);
            HealthText.text = "HP " + _playerHP;
            if (HealthBarFill != null) HealthBarFill.fillAmount = (float)_playerHP / MaxHealth;

            // loss condition
            if (_playerHP <= 0 && State == GameState.Playing)
                SetState(GameState.GameOver);
        }
    }

    public int Score
    {
        get { return _score; }
        private set
        {
            _score = value;
            ScoreText.text = "Score " + _score;
        }
    }

    void Awake()
    {
        Instance = this;
        _audio = GetComponent<AudioSource>();
    }

    void Start()
    {
        Health = MaxHealth;
        Score = 0;
        if (DamageFlash != null) DamageFlash.color = new Color(1, 0, 0, 0);
        MessageText.text = "";

        if (_skipStartMenu)
        {
            _skipStartMenu = false;
            StartGame();
        }
        else
        {
            SetState(GameState.Start);
        }
    }

    void Update()
    {
        // Escape pauses and un-pauses
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (State == GameState.Playing) SetState(GameState.Paused);
            else if (State == GameState.Paused) SetState(GameState.Playing);
        }

        // fade the red damage flash out
        if (DamageFlash != null && DamageFlash.color.a > 0f)
        {
            Color c = DamageFlash.color;
            c.a = Mathf.MoveTowards(c.a, 0f, Time.unscaledDeltaTime * 1.5f);
            DamageFlash.color = c;
        }
    }

    // ---------- the state machine for the whole game ----------
    public void SetState(GameState newState)
    {
        State = newState;

        // show only the panel that belongs to this state
        StartPanel.SetActive(newState == GameState.Start);
        HUDPanel.SetActive(newState == GameState.Playing || newState == GameState.Paused);
        PausePanel.SetActive(newState == GameState.Paused);
        GameOverPanel.SetActive(newState == GameState.GameOver);
        MissionCompletePanel.SetActive(newState == GameState.MissionComplete);
        HelpPanel.SetActive(false);

        // freeze the game everywhere except while playing
        Time.timeScale = newState == GameState.Playing ? 1f : 0f;

        // lock the mouse to the game while playing, free it for menus
        bool playing = newState == GameState.Playing;
        Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !playing;

        if (newState == GameState.GameOver)
        {
            GameOverScoreText.text = "Score: " + Score + "\nEnemies destroyed: " + _kills;
            PlaySound(GameOverSound);
        }
        else if (newState == GameState.MissionComplete)
        {
            float time = Time.time - _startTime;
            MissionScoreText.text = "Score: " + Score + "\nEnemies destroyed: " + _kills +
                                    "\nTime: " + Mathf.FloorToInt(time / 60f) + ":" + Mathf.FloorToInt(time % 60f).ToString("00");
            PlaySound(MissionCompleteSound);
        }
    }

    // ---------- called by buttons ----------
    public void StartGame()
    {
        PlaySound(ButtonSound);
        _startTime = Time.time;
        SetState(GameState.Playing);
        ShowMessage("Reach the reactor core and destroy it", 4f);
    }

    public void ShowHelp(bool show)
    {
        PlaySound(ButtonSound);
        HelpPanel.SetActive(show);
    }

    public void ResumeGame()
    {
        PlaySound(ButtonSound);
        SetState(GameState.Playing);
    }

    public void RestartGame()
    {
        _skipStartMenu = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void BackToMenu()
    {
        _skipStartMenu = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ---------- called by other scripts ----------
    public void DamagePlayer(int amount)
    {
        if (State != GameState.Playing) return;
        Health -= amount;
        PlaySound(PlayerHurtSound);
        if (DamageFlash != null) DamageFlash.color = new Color(1, 0, 0, 0.35f);
    }

    public void HealPlayer(int amount)
    {
        Health += amount;
    }

    public void EnemyKilled(int points)
    {
        _kills++;
        Score += points;
    }

    public void AddScore(int points)
    {
        Score += points;
    }

    public void MissionComplete()
    {
        if (State == GameState.Playing) SetState(GameState.MissionComplete);
    }

    public void SetObjective(string objective)
    {
        ObjectiveText.text = "OBJECTIVE: " + objective;
    }

    public void UpdateAmmo(int inMagazine, int reserve, bool reloading)
    {
        if (AmmoText == null) return;
        AmmoText.text = reloading ? "RELOADING..." : inMagazine + " / " + reserve;
        AmmoText.color = (!reloading && inMagazine == 0) ? Color.red : Color.white;
    }

    public void ShowMessage(string message, float seconds)
    {
        StopAllCoroutines();
        StartCoroutine(MessageRoutine(message, seconds));
    }

    IEnumerator MessageRoutine(string message, float seconds)
    {
        MessageText.text = message;
        yield return new WaitForSecondsRealtime(seconds);
        MessageText.text = "";
    }

    void PlaySound(AudioClip clip)
    {
        if (clip != null && _audio != null) _audio.PlayOneShot(clip);
    }
}
