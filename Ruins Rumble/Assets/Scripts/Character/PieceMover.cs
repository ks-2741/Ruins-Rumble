using System;
using System.Collections;
using UnityEngine;

// Moves a board piece like a hand would: lift up, carry across, set down.
public class PieceMover : MonoBehaviour
{
    [SerializeField] private float liftHeight = 2f;     // world units above the board
    [SerializeField] private float liftTime = 0.25f;    // seconds to go up
    [SerializeField] private float travelSpeed = 8f;    // world units per second
    [SerializeField] private float lowerTime = 0.2f;    // seconds to come down

    [Header("Set down sound")]
    [SerializeField] private AudioClip placeSound;
    [Tooltip("Seconds after the piece starts coming down. Higher plays the sound later.")]
    [SerializeField, Range(0f, 1f)] private float soundDelay = 0.18f;
    [SerializeField, Range(0f, 1f)] private float soundVolume = 1f;

    public bool IsMoving { get; private set; }

    // Returns false if the piece is already moving.
    // Only the target's X and Z are used, so the piece keeps its own resting height.
    public bool MoveTo(Vector3 target, Action onArrived = null)
    {
        if (IsMoving) return false;
        StartCoroutine(MoveRoutine(target, onArrived));
        return true;
    }

    private IEnumerator MoveRoutine(Vector3 target, Action onArrived)
    {
        IsMoving = true;

        Vector3 start = transform.position;
        Vector3 end = new Vector3(target.x, start.y, target.z);
        Vector3 startRaised = start + Vector3.up * liftHeight;
        Vector3 endRaised = end + Vector3.up * liftHeight;

        yield return Glide(start, startRaised, liftTime);
        yield return Glide(startRaised, endRaised, Vector3.Distance(start, end) / travelSpeed);
        StartCoroutine(PlayPlaceSound());   // timed from the start of the descent
        yield return Glide(endRaised, end, lowerTime);

        IsMoving = false;
        onArrived?.Invoke();
    }

    private IEnumerator PlayPlaceSound()
    {
        if (placeSound == null) yield break;
        yield return new WaitForSeconds(soundDelay);

        AudioSource source = GetComponent<AudioSource>();
        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D, so it's equally loud anywhere on the board
        }
        source.PlayOneShot(placeSound, soundVolume);
    }

    // Smoothly moves between two points, easing in and out.
    private IEnumerator Glide(Vector3 from, Vector3 to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration));
            yield return null;
        }
        transform.position = to;
    }
}