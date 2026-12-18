using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class efftest2 : MonoBehaviour
{
    private void Start()
    {
        var ps = GetComponent<ParticleSystem>();

        Debug.Log($"PS Start / active={gameObject.activeInHierarchy}");
        Debug.Log($"PS isPlaying={ps.isPlaying}");
        Debug.Log($"PS isEmitting={ps.isEmitting}");
        Debug.Log($"PS particleCount={ps.particleCount}");

        ps.Play();

        Debug.Log($"PS After Play / isPlaying={ps.isPlaying}");
    }
}
