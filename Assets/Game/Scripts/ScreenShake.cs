using UnityEngine;

public class ScreenShake : MonoBehaviour
{
    public float shakeDuration = 0.5f;
    public float shakeMagnitude = 5.0f;
    public float shakeFrequency = 10.0f;

    private float shakeTimer;
    private float lastShakeTime;

    // Smoothing variables
    private float currentRoll;
    private float targetRoll;

    private void Start()
    {
        lastShakeTime = -shakeFrequency;
    }

    // How hard the current shake is, as a multiple of shakeMagnitude
    private float shakeStrength = 1.0f;

    /// <summary>Shakes the view, <paramref name="strength"/> times as hard and <paramref name="length"/> times as long as usual.</summary>
    public void Shake(float strength = 1.0f, float length = 1.0f)
    {
        // a scratch does not calm the shake of a heavier blow still going
        shakeStrength = shakeTimer > 0.0f ? Mathf.Max(shakeStrength, strength) : strength;
        shakeTimer = Mathf.Max(shakeTimer, shakeDuration * length);
        currentRoll = 0.0f; // Start from zero roll
    }

    private void Update()
    {
        // With the clock stopped - the game menu, the map, a conversation - the view is level, not held
        // at the roll it had; the shake goes on when the clock does.
        if (Time.timeScale == 0.0f)
        {
            transform.localRotation = Quaternion.identity;
            return;
        }

        if (shakeTimer > 0)
        {
            // Update target roll at the specified frequency
            if (Time.time - lastShakeTime >= 1.0f / shakeFrequency)
            {
                targetRoll = Random.Range(-1.0f, 1.0f) * shakeMagnitude * shakeStrength; // New random target
                lastShakeTime = Time.time;
            }

            // Smoothly interpolate towards the target roll
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, Time.deltaTime * shakeFrequency * 2.0f); // Adjust the 2f for speed

            transform.localRotation = Quaternion.Euler(0.0f, 0.0f, currentRoll);

            shakeTimer -= Time.deltaTime;
        }
        else
        {
            transform.localRotation = Quaternion.identity;
            currentRoll = 0; // Reset roll for next shake
        }
    }
}
