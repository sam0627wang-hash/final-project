using UnityEngine;

// UI and event sounds. Drag audio clips into the slots to use your own; any empty slot falls back
// to a sound synthesised in code (see Synth in GameAudio.cs), so the game always has sound.
public class SoundFx : MonoBehaviour
{
    public AudioClip click;     // any button press
    public AudioClip good;      // a good outcome (net gain)
    public AudioClip bad;       // a bad outcome (net loss)
    public AudioClip win;       // survived the month
    public AudioClip gameOver;  // failed
    [Range(0f, 1f)] public float volume = 0.8f;

    AudioSource src;

    void Awake()
    {
        src = GetComponent<AudioSource>();
        if (src == null) src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        if (click == null) click = Synth.Click();
        if (good == null) good = Synth.Good();
        if (bad == null) bad = Synth.Bad();
        if (win == null) win = Synth.Win();
        if (gameOver == null) gameOver = Synth.GameOver();
    }

    void Play(AudioClip clip, float gain = 1f)
    {
        if (clip != null && src != null) src.PlayOneShot(clip, volume * gain);
    }

    public void Click() { Play(click, 0.7f); }
    public void Good() { Play(good); }
    public void Bad() { Play(bad); }
    public void Win() { Play(win); }
    public void GameOver() { Play(gameOver); }

    public void Coin() { Play(Synth.Coin(), 0.6f); }
    public void Pop() { Play(Synth.Pop(), 0.5f); }
    public void Chime() { Play(Synth.Chime(), 0.8f); }
    public void PhoneOpen() { Play(Synth.PhoneOpen(), 0.6f); }
    public void PhoneClose() { Play(Synth.PhoneClose(), 0.5f); }
    public void Page() { Play(Synth.Page(), 0.8f); }
    public void Crash() { Play(Synth.Crash()); }
    public void Bell() { Play(Synth.Bell(), 0.7f); }
    public void Morning() { Play(Synth.Morning(), 0.55f); }
}
