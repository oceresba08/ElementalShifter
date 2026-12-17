using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class SecretWrathKey : MonoBehaviour
{
    public bool enableShortcut = true;
    public Key wrathKey = Key.O;
    public GodWrathController godWrath;
    public EnvironmentWrathDirector levelDirector;
    public ForestWrathDirector forestDirector;
    public ErisBossPhaseDirector eris;
    private bool triggered;

    private void Update()
    {
        if (!enableShortcut || triggered || Time.timeScale <= 0f ||
            Keyboard.current == null || !Keyboard.current[wrathKey].wasPressedThisFrame) return;
        ActivateWrath();
    }

    [ContextMenu("TEST: Activate Wrath")]
    public void ActivateWrath()
    {
        if (!Application.isPlaying || triggered || Time.timeScale <= 0f) return;
        if (levelDirector == null) levelDirector = FindFirstObjectByType<EnvironmentWrathDirector>();
        if (forestDirector == null) forestDirector = FindFirstObjectByType<ForestWrathDirector>();
        if (eris == null) eris = FindFirstObjectByType<ErisBossPhaseDirector>();
        if ((levelDirector != null && levelDirector.Finished) ||
            (forestDirector != null && forestDirector.Finished)) return;
        if (eris != null)
        {
            eris.TestFirst(); // Demonstrate copied Wrath without faking kills.
            triggered = true;
        }
        else
        {
            if (godWrath == null && levelDirector != null) godWrath = levelDirector.godWrath;
            if (godWrath == null) godWrath = FindFirstObjectByType<GodWrathController>();
            if (godWrath != null)
            {
                if (!godWrath.WrathActive) godWrath.BeginWrath();
                triggered = godWrath.WrathActive;
            }
            else if (forestDirector != null)
            {
                if (!forestDirector.WrathActive)
                {
                    var method = forestDirector.GetType().GetMethod("BeginWrath", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null);
                    if (method != null) method.Invoke(forestDirector, null);
                }
                triggered = forestDirector.WrathActive;
            }
        }
        if (triggered) Debug.Log("[DEMO] Wrath shortcut activated.", this);
        else Debug.LogWarning("[DEMO] No compatible Wrath controller activated. Check scene references.", this);
    }
}
