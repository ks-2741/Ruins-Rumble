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
        yield return Glide(endRaised, end, lowerTime);

        IsMoving = false;
        onArrived?.Invoke();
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