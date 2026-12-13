using System.Collections;
using TMPro;
using UnityEngine;

public class WinSequence : MonoBehaviour
{
    [System.Serializable]
    public class Ending
    {
        public string winnerName;
        public Camera camera;
        public Transform pointA;
        public Transform pointB;
        public Transform losingSummoner; // the one that falls over
    }

    [Header("Endings")]
    [SerializeField] Ending heroEnding = new Ending { winnerName = "Hero" };
    [SerializeField] Ending evilEnding = new Ending { winnerName = "Evil Mage" };
    [SerializeField] float moveTime = 4f;
    [SerializeField] AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Summoner fall")]
    [SerializeField] int charactersPerSide = 6;
    [SerializeField] float fallTime = 1.2f;

    [Header("Winner screen (its own Canvas)")]
    [SerializeField] GameObject winnerPanel;
    [SerializeField] TMP_Text winnerText;

    [Header("Optional: controls to stop on win")]
    [SerializeField] MonoBehaviour[] scriptsToDisable;

    bool hasPlayed;
    int heroDeaths;
    int evilDeaths;

    void Awake()
    {
        heroEnding.camera.gameObject.SetActive(false);
        evilEnding.camera.gameObject.SetActive(false);
        winnerPanel.SetActive(false);
    }

    // Call one of these once each time a character dies
    public void HeroCharacterDied()
    {
        heroDeaths++;
        if (heroDeaths >= charactersPerSide) EvilWins();
    }

    public void EvilCharacterDied()
    {
        evilDeaths++;
        if (evilDeaths >= charactersPerSide) HeroWins();
    }

    public void HeroWins() => Play(heroEnding);
    public void EvilWins() => Play(evilEnding);

    void Play(Ending ending)
    {
        if (hasPlayed) return;
        hasPlayed = true;
        StartCoroutine(Run(ending));
    }

    IEnumerator Run(Ending ending)
    {
        foreach (var script in scriptsToDisable)
            if (script) script.enabled = false;

        HideGameUI();
        SwitchTo(ending.camera);

        Transform cam = ending.camera.transform;
        Transform a = ending.pointA;
        Transform b = ending.pointB;

        for (float t = 0f; t < moveTime; t += Time.deltaTime)
        {
            float k = ease.Evaluate(t / moveTime);
            cam.SetPositionAndRotation(
                Vector3.Lerp(a.position, b.position, k),
                Quaternion.Slerp(a.rotation, b.rotation, k));
            yield return null;
        }

        cam.SetPositionAndRotation(b.position, b.rotation);

        yield return FallOver(ending);
        yield return new WaitForSeconds(0.5f);

        winnerText.text = $"WINNER!\n{ending.winnerName}";
        winnerPanel.SetActive(true);
    }

    // Tips the losing summoner backwards over the edge of its base
    IEnumerator FallOver(Ending ending)
    {
        Transform loser = ending.losingSummoner;
        Transform winner = (ending == heroEnding ? evilEnding : heroEnding).losingSummoner;

        Vector3 away = loser.position - winner.position;
        away.y = 0f;
        away.Normalize();

        var renderers = loser.GetComponentsInChildren<Renderer>();
        Bounds bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);

        float halfWidth = Mathf.Abs(away.x) * bounds.extents.x + Mathf.Abs(away.z) * bounds.extents.z;
        Vector3 pivot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) + away * halfWidth;
        Vector3 axis = Vector3.Cross(Vector3.up, away);

        float angle = 0f;
        for (float t = 0f; t < fallTime; t += Time.deltaTime)
        {
            float k = t / fallTime;
            float target = 90f * k * k; // starts slow, speeds up
            loser.RotateAround(pivot, axis, target - angle);
            angle = target;
            yield return null;
        }

        loser.RotateAround(pivot, axis, 90f - angle);
    }

    // Finds the UI that exists right now, including anything made at runtime
    void HideGameUI()
    {
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            bool isWinnerUI = winnerPanel.transform.IsChildOf(canvas.transform)
                              || canvas.transform.IsChildOf(winnerPanel.transform);
            if (!isWinnerUI) canvas.enabled = false;
        }

        foreach (var doc in FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
            doc.enabled = false;
    }

    void SwitchTo(Camera winCamera)
    {
        winCamera.transform.SetPositionAndRotation(
            winCamera == heroEnding.camera ? heroEnding.pointA.position : evilEnding.pointA.position,
            winCamera == heroEnding.camera ? heroEnding.pointA.rotation : evilEnding.pointA.rotation);
        winCamera.gameObject.SetActive(true);
        winCamera.depth = 100;

        foreach (var other in Camera.allCameras)
            if (other != winCamera) other.gameObject.SetActive(false);
    }

    // In Play mode: right-click the component header to test either ending
    [ContextMenu("Test Hero Win")]
    void TestHero() => HeroWins();

    [ContextMenu("Test Evil Win")]
    void TestEvil() => EvilWins();
}