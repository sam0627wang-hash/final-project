using UnityEngine;

// OPTIONAL. Add this component to the GameManager object and drag audio clips into the slots.
// Empty slots are simply silent, so the game works fine without any sound files.
public class SoundFx : MonoBehaviour
{
    public AudioClip click;     // any button press
    public AudioClip good;      // a good outcome (net gain)
    public AudioClip bad;       // a bad outcome (net loss)
    public AudioClip win;       // survived the month
    public AudioClip gameOver;  // failed

    AudioSource src;

    void Awake()
    {
        src = GetComponent<AudioSource>();
        if (src == null) src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
    }

    void Play(AudioClip clip)
    {
        if (clip != null && src != null) src.PlayOneShot(clip);
    }

    public void Click() { Play(click); }
    public void Good() { Play(good); }
    public void Bad() { Play(bad); }
    public void Win() { Play(win); }
    public void GameOver() { Play(gameOver); }
}
