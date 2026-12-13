using UnityEngine;

public enum PowerUpType
{
    ExtraHealth,
    ExtraJump,
    InvulnerableDash
}

[CreateAssetMenu(fileName = "NovaCarta", menuName = "Jogo/Carta de PowerUp")]
public class PowerUpCardData : ScriptableObject
{
    [Header("Identificação")]
    public string cardID;
    public string cardName;
    public PowerUpType powerUpType;

    [TextArea(2, 4)]
    public string description;

    [Header("Valores de Referência (Para usar depois nos efeitos)")]
    public int intValue = 1;
    public float cooldownValue = 2f;

    [Header("Visual")]
    public Sprite cardArtwork;
    public Sprite icon;
}