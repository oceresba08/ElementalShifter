using System;
using UnityEngine;

[Serializable]
public class MythicLevelSoundscape
{
    public AudioClip music;
    public AudioClip ambience;
    public AudioClip wrathMusic;
    [Range(0f, 1f)] public float musicVolume = .65f;
    [Range(0f, 1f)] public float ambienceVolume = .35f;
}

[CreateAssetMenu(fileName = "MythicAudioCatalog", menuName = "Elemental Shifter/Audio Catalog")]
public class MythicAudioCatalog : ScriptableObject
{
    [Header("Music and ambience by chapter")]
    public MythicLevelSoundscape mainMenu = new MythicLevelSoundscape();
    public MythicLevelSoundscape demeter = new MythicLevelSoundscape();
    public MythicLevelSoundscape zeus = new MythicLevelSoundscape();
    public MythicLevelSoundscape poseidon = new MythicLevelSoundscape();
    public MythicLevelSoundscape hades = new MythicLevelSoundscape();
    public MythicLevelSoundscape artemis = new MythicLevelSoundscape();
    public MythicLevelSoundscape apollo = new MythicLevelSoundscape();
    public MythicLevelSoundscape athena = new MythicLevelSoundscape();
    public MythicLevelSoundscape nyx = new MythicLevelSoundscape();
    public MythicLevelSoundscape dionysus = new MythicLevelSoundscape();
    public MythicLevelSoundscape eris = new MythicLevelSoundscape();

    [Header("Shared effects (arrays allow random variants)")]
    public AudioClip[] charge;
    public AudioClip[] spin;
    public AudioClip[] slamLaunch;
    public AudioClip[] slamImpact;
    public AudioClip[] obol;
    public AudioClip[] transformElement;
    public AudioClip[] skill;
    public AudioClip[] ultimate;
    public AudioClip[] wrathStinger;
    public AudioClip[] victory;
    public AudioClip[] defeat;
    public AudioClip[] uiClick;
    [Range(0f, 1f)] public float effectsVolume = .8f;
    [Range(0f, 1f)] public float obolVolume = .65f;
    [Range(0f, 1f)] public float attackVolume = .8f;
    [Min(.05f)] public float musicFadeSeconds = 1f;
    public bool logEvents = false;

    public MythicLevelSoundscape ForChapter(int chapter)
    {
        switch (chapter)
        {
            case 1: return demeter;
            case 2: return zeus;
            case 3: return poseidon;
            case 4: return hades;
            case 5: return artemis;
            case 6: return apollo;
            case 7: return athena;
            case 8: return nyx;
            case 9: return dionysus;
            case 10: return eris;
            case 0: return mainMenu;
            default: return null;
        }
    }
}
