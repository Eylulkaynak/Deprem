using System;
using System.Collections;
using System.Collections.Generic;
using Deprem.Learning;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Runs the shake table and switches between floor pieces already placed in the scene.</summary>
[DisallowMultipleComponent]
public sealed class QuakeWorkshopManager : MonoBehaviour
{
    [Serializable]
    public struct Plan
    {
        public string title;
        public string firstHint;
        [Range(1, 3)] public int floors;
        [Range(0, 3)] public int heavyFloors;
        [Range(0, 3)] public int braceLimit;
        [Min(0.1f)] public float shakeStrength;
    }

    [Header("Bölüm planları")]
    public Plan[] plans;
    [Header("Sarsma tablası")]
    public Transform table;
    public GameObject[] lightFloors, heavyFloors, braces;
    public ParticleSystem placement, dust, success;
    [Header("Atölye sesleri")]
    public AudioSource effectsSource, shakeSource;
    public AudioClip pieceSound, undoSound, successSound, retrySound;
    [Header("Atölye panosu")]
    public TMP_Text levelText, titleText, goalText, statusText, inventoryText, testLabel;
    public Button lightButton, heavyButton, braceButton, undoButton, testButton;

    enum Phase { Building, Shaking, Repair, Passed }
    enum Piece { Light, Heavy, Brace }
    const int Slots = 3;
    const float TestDuration = 2.3f;
    readonly Stack<Piece> moves = new Stack<Piece>();
    readonly bool[] heavy = new bool[Slots], braced = new bool[Slots];
    readonly float[] demandRatio = new float[Slots];
    readonly Vector3[] floorRest = new Vector3[Slots];
    Vector3 tableRest;
    int level, count, heavyCount, braceCount;
    Phase phase;
    Plan Current => plans[level];

    void Start()
    {
        tableRest = table.localPosition;
        for (int i = 0; i < Slots; i++)
            floorRest[i] = lightFloors[i].transform.localPosition;
        StartPlan(0);
    }

    void StartPlan(int index)
    {
        level = index;
        phase = Phase.Building;
        count = heavyCount = braceCount = 0;
        moves.Clear();
        Array.Clear(heavy, 0, Slots);
        Array.Clear(braced, 0, Slots);
        placement.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        success.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        goalText.text = Current.heavyFloors == 0 ? "Tek katlı, hafif bir ev kur." :
            $"{Current.floors} kat kur. {Current.heavyFloors} tanesi ağır olsun.";
        levelText.text = $"BÖLÜM {level + 1} / {plans.Length}";
        titleText.text = Current.title;
        Refresh(Current.firstHint);
    }

    public void AddLight() => AddFloor(false);
    public void AddHeavy() => AddFloor(true);

    void AddFloor(bool isHeavy)
    {
        if (phase != Phase.Building || count >= Current.floors) return;
        if (isHeavy ? heavyCount >= Current.heavyFloors :
            count - heavyCount >= Current.floors - Current.heavyFloors) return;
        heavy[count] = isHeavy;
        if (isHeavy) heavyCount++;
        count++;
        moves.Push(isHeavy ? Piece.Heavy : Piece.Light);
        Refresh(count == Current.floors ? "Kulen hazır. Sarsıntıyı başlat!" :
            braceCount < Current.braceLimit ? "Bu kata çapraz takabilir ya da kat ekleyebilirsin." : "Sıradaki katı yerleştir.");
        PlaceFx();
    }

    public void AddBrace()
    {
        if (phase != Phase.Building || count == 0 || braced[count - 1] || braceCount >= Current.braceLimit) return;
        braced[count - 1] = true;
        braceCount++;
        moves.Push(Piece.Brace);
        Refresh(count == Current.floors ? "Destek yerinde. Sarsıntıyı başlat!" : "Çapraz yerinde. Sıradaki katı ekle.");
        PlaceFx();
    }

    public void Undo()
    {
        if (phase != Phase.Building || moves.Count == 0) return;
        Piece last = moves.Pop();
        if (last == Piece.Brace)
        {
            braced[count - 1] = false;
            braceCount--;
        }
        else
        {
            count--;
            if (heavy[count]) heavyCount--;
            heavy[count] = false;
        }
        Play(undoSound);
        Refresh(count == 0 ? Current.firstHint : "Şimdi en üstteki katı değiştirebilirsin.");
    }

    public void PrimaryAction()
    {
        switch (phase)
        {
            case Phase.Building when count == Current.floors:
                StartCoroutine(TestStructure());
                break;
            case Phase.Repair:
                phase = Phase.Building;
                Refresh("Geri al ile istediğin kata dönüp düzenle.");
                break;
            case Phase.Passed:
                StartPlan((level + 1) % plans.Length);
                break;
        }
    }

    // A toy model. Mass higher up adds leverage. Two adjacent braced stories share load.
    int Measure()
    {
        int weakest = 0;
        for (int i = 0; i < count; i++)
        {
            float load = 0f;
            for (int j = i; j < count; j++)
                load += (heavy[j] ? 2f : 1f) * (1f + 0.8f * (j - i));
            float support = braced[i] ? 9.3f : 4.5f;
            if (braced[i] && i + 1 < count && braced[i + 1]) support += 3.4f;
            demandRatio[i] = load * Current.shakeStrength / support;
            if (demandRatio[i] > demandRatio[weakest]) weakest = i;
        }
        return weakest;
    }

    IEnumerator TestStructure()
    {
        phase = Phase.Shaking;
        int weakest = Measure();
        Refresh("Tablayı izle. Hangi kat daha çok esniyor?");
        float volume = SfxVolume();
        if (volume > 0f) { shakeSource.volume = volume * 0.38f; shakeSource.Play(); }
        dust.Play();
        for (float time = 0f; time < TestDuration; time += Time.deltaTime)
        {
            float envelope = Mathf.Sin(Mathf.PI * time / TestDuration);
            float wave = Mathf.Sin(time * 16f) + 0.22f * Mathf.Sin(time * 27f);
            float motion = wave * envelope;
            table.localPosition = tableRest + Vector3.right * (motion * Current.shakeStrength * 0.075f);
            float drift = 0f;
            for (int i = 0; i < count; i++)
            {
                float bend = Mathf.Pow(Mathf.Min(demandRatio[i], 2.4f), 1.8f);
                float tilt = motion * bend * 5f;
                SetPose(i, drift, tilt);
                drift -= Mathf.Sin(tilt * Mathf.Deg2Rad) * 1.6f;
            }
            yield return null;
        }
        shakeSource.Stop();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        table.localPosition = tableRest;
        for (int i = 0; i < count; i++) SetPose(i, 0f, 0f);
        float peak = demandRatio[weakest];
        int score = Mathf.Clamp(Mathf.FloorToInt(100f - 40f * peak), 0, 100);
        phase = peak <= 1f ? Phase.Passed : Phase.Repair;
        if (phase == Phase.Passed)
        {
            success.Play();
            Play(successSound);
            Refresh(level + 1 == plans.Length ? $"Dört yapı da ayakta! Model puanı {score}/100." :
                $"Kulen dayandı! Model puanı {score}/100.");
        }
        else
        {
            Play(retrySound);
            string hint = braced[weakest] ? "Ağır katları aşağıya al." : $"{weakest + 1}. kata çapraz ekle.";
            Refresh($"Model puanı {score}/100. {hint}");
        }
    }

    void SetPose(int index, float side, float tilt)
    {
        Transform floor = (heavy[index] ? heavyFloors[index] : lightFloors[index]).transform;
        floor.localPosition = floorRest[index] + Vector3.right * side;
        floor.localRotation = Quaternion.Euler(0f, 0f, tilt);
        Transform brace = braces[index].transform;
        brace.localPosition = floor.localPosition;
        brace.localRotation = floor.localRotation;
    }

    void PlaceFx()
    {
        Transform piece = (heavy[count - 1] ? heavyFloors[count - 1] : lightFloors[count - 1]).transform;
        placement.transform.position = piece.TransformPoint(new Vector3(0f, 0.8f, -0.9f));
        placement.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        placement.Play();
        Play(pieceSound);
    }

    void Refresh(string hint)
    {
        for (int i = 0; i < Slots; i++)
        {
            lightFloors[i].SetActive(i < count && !heavy[i]);
            heavyFloors[i].SetActive(i < count && heavy[i]);
            braces[i].SetActive(i < count && braced[i]);
        }
        statusText.text = hint;
        inventoryText.text = $"Kat {count}/{Current.floors}   ·   Çapraz {braceCount}/{Current.braceLimit}";
        bool editing = phase == Phase.Building;
        lightButton.interactable = editing && count - heavyCount < Current.floors - Current.heavyFloors;
        heavyButton.interactable = editing && heavyCount < Current.heavyFloors;
        braceButton.interactable = editing && count > 0 && !braced[count - 1] && braceCount < Current.braceLimit;
        undoButton.interactable = editing && moves.Count > 0;
        testButton.interactable = phase != Phase.Shaking && (!editing || count == Current.floors);
        testLabel.text = phase switch
        {
            Phase.Shaking => "Sınanıyor…",
            Phase.Repair => "Düzelt",
            Phase.Passed => level + 1 == plans.Length ? "Baştan oyna" : "Sonraki",
            _ => "Sına"
        };
    }

    static float SfxVolume()
    {
        var settings = LearningProgress.Current.Data;
        return settings.effects ? settings.volume : 0f;
    }

    void Play(AudioClip clip)
    {
        float volume = SfxVolume();
        if (volume > 0f && clip != null) effectsSource.PlayOneShot(clip, volume);
    }

    public void ExitWorkshop()
    {
        if (LearningGameBridge.Instance != null) LearningGameBridge.Instance.ReturnToLearning();
        else
        {
            LearningGameBridge.ReturnedFromGame = true;
            SceneManager.LoadScene(LearningGameBridge.SceneName);
        }
    }
}
