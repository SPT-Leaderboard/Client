using Newtonsoft.Json;

namespace SPTLeaderboard.Data.Internal;

public class CustomizedObject
{
    public int kills { get; set; } = 0;
    
    public int headshots { get; set; } = 0;

    // StatTrack 3 renamed the field; the leaderboard API still expects "headshots".
    [JsonProperty("HeadshotKills")]
    private int HeadshotKills { set => headshots = value; }
    
    public int totalShots { get; set; } = 0;
    
    public int timesLost { get; set; } = 0;
}