using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EffTest : MonoBehaviour
{
    [SerializeField] private ParticleSystem ps;

    private void Start()
    {
        Logger.Log($"PS Playing: {ps.isPlaying}");
        Logger.Log($"PS Stopped: {ps.isStopped}");
        Logger.Log($"PS Count: {ps.particleCount}");
        Logger.Log($"TimeScale: {Time.timeScale}");

        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Play(true);
    }

    private void Update()
    {
        Logger.Log($"PS Count: {ps.particleCount}");
        
    }
}
