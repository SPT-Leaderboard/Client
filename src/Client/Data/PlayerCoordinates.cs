using Newtonsoft.Json;
using UnityEngine;

namespace SPTLeaderboard.Data
{
    public readonly struct PlayerCoordinates(Vector3 position)
    {
        [JsonProperty("x")]
        public float X { get; } = position.x;

        [JsonProperty("y")]
        public float Y { get; } = position.y;

        [JsonProperty("z")]
        public float Z { get; } = position.z;
    }
}
