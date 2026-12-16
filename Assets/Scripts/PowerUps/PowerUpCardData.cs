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

    [Header("Valores de Referência")]
    public int intValue = 1;
    public float cooldownValue = 2f;

    [Header("Ícones por Jogador")]
    public Sprite player1Icon;
    public Sprite player2Icon;

    [Header("Ícone Padrão")]
    public Sprite icon;

    public Sprite GetIconForPlayer(int playerNumber)
    {
        if (playerNumber == 1 && player1Icon != null) return player1Icon;
        if (playerNumber == 2 && player2Icon != null) return player2Icon;
        return icon;
    }
}