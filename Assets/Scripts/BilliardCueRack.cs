using UnityEngine;

// Компонент стойки с киями: хранит стоящие в стойке кии и скрывает один кий, пока его держит игрок.
public class BilliardCueRack : MonoBehaviour
{
    public GameObject[] rackCues;
    private bool cueTaken;

    public bool IsCueTaken => cueTaken;

    public void SetCueTaken(bool taken)
    {
        cueTaken = taken;
        if (rackCues == null || rackCues.Length == 0) return;
        // Скрываем последний кий на стойке, пока он в руках игрока
        GameObject slot = rackCues[rackCues.Length - 1];
        if (slot != null) slot.SetActive(!taken);
    }
}
