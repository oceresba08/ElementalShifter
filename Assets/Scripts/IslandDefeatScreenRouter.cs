
using System;
using TMPro;
using UnityEngine;

public class IslandDefeatScreenRouter : MonoBehaviour
{
    [Header("Island Director")]
    public IslandWrathDirector director;

    [Header("Existing Ending Panels")]
    public GameObject voidDeathPanel;
    public GameObject godWrathPanel;
    public GameObject sourcesDepletedPanel;

    [Header("Optional Text")]
    public TMP_Text godWrathReasonText;
    public TMP_Text voidDeathReasonText;
    public TMP_Text sourcesDepletedReasonText;

    [Header("Debug")]
    public bool logEndings = true;

    private IslandWrathDirector subscribedDirector;

    private void OnEnable()
    {
        ConnectToDirector();
    }

    private void Start()
    {
        ConnectToDirector();
        HideAllPanels();
    }

    private void ConnectToDirector()
    {
        if (director == null)
            director =
                FindFirstObjectByType<IslandWrathDirector>();

        if (director == subscribedDirector)
            return;

        DisconnectFromDirector();

        if (director != null)
        {
            subscribedDirector = director;
            subscribedDirector.GameLost += HandleGameLost;
        }
    }

    private void HandleGameLost(string reason)
    {
        ShowDefeat(reason);
    }

    public void ShowDefeat(string reason)
    {
        HideAllPanels();

        if (string.IsNullOrEmpty(reason))
            reason = "ELEMENTAL CONNECTION LOST";

        string normalized = reason.ToUpperInvariant();

        bool godDeath =
            normalized.Contains("POSEIDON'S WRATH") ||
            normalized.Contains("POSEIDON'S JUDGMENT");

        bool sourcesDepleted =
            normalized.Contains("SOURCES EXHAUSTED") ||
            normalized.Contains("SOURCES DEPLETED");

        if (godDeath)
        {
            if (godWrathPanel != null)
                godWrathPanel.SetActive(true);

            if (godWrathReasonText != null)
            {
                godWrathReasonText.text =
                    normalized.Contains("JUDGMENT")
                    ? "POSEIDON'S JUDGMENT"
                    : "POSEIDON'S WRATH";
            }
        }
        else if (sourcesDepleted)
        {
            if (sourcesDepletedPanel != null)
                sourcesDepletedPanel.SetActive(true);

            if (sourcesDepletedReasonText != null)
            {
                sourcesDepletedReasonText.text =
                    "ALL ELEMENT SOURCES EXHAUSTED";
            }
        }
        else
        {
            if (voidDeathPanel != null)
                voidDeathPanel.SetActive(true);

            if (voidDeathReasonText != null)
                voidDeathReasonText.text = reason;
        }

        if (logEndings)
        {
            Debug.Log(
                "Island defeat screen selected: " +
                reason,
                this
            );
        }
    }

    public void HideAllPanels()
    {
        if (voidDeathPanel != null)
            voidDeathPanel.SetActive(false);

        if (godWrathPanel != null)
            godWrathPanel.SetActive(false);

        if (sourcesDepletedPanel != null)
            sourcesDepletedPanel.SetActive(false);
    }

    private void DisconnectFromDirector()
    {
        if (subscribedDirector != null)
        {
            subscribedDirector.GameLost -= HandleGameLost;
            subscribedDirector = null;
        }
    }

    private void OnDisable()
    {
        DisconnectFromDirector();
    }

    [ContextMenu("TEST: Poseidon Wrath Ending")]
    public void TestGodEnding()
    {
        if (Application.isPlaying)
            ShowDefeat("POSEIDON'S WRATH");
    }

    [ContextMenu("TEST: Void Ending")]
    public void TestVoidEnding()
    {
        if (Application.isPlaying)
            ShowDefeat("ELEMENTAL CONNECTION LOST");
    }

    [ContextMenu("TEST: Sources Ending")]
    public void TestSourcesEnding()
    {
        if (Application.isPlaying)
            ShowDefeat("ALL ELEMENT SOURCES EXHAUSTED");
    }
}
