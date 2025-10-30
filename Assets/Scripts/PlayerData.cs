using UnityEngine;
using Unity.Netcode;

/// <summary>
/// Enum to define player roles
/// </summary>
public enum PlayerRole
{
    None,
    Hero,
    Villain
}

/// <summary>
/// Class to store player data including their selected role
/// </summary>
public class PlayerData : INetworkSerializable
{
    public ulong clientId;
    public PlayerRole role;

    public PlayerData()
    {
        clientId = 0;
        role = PlayerRole.None;
    }

    public PlayerData(ulong clientId, PlayerRole role)
    {
        this.clientId = clientId;
        this.role = role;
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref clientId);
        serializer.SerializeValue(ref role);
    }
}