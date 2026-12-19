using BepInEx.Configuration;
using SPTLeaderboard.Utils;
using UnityEngine;

namespace SPTLeaderboard.Configuration
{
	/// <summary>
	/// Model with config fields
	/// </summary>
	public class Settings
	{
		public static Settings Instance { get; private set; }

		internal static bool CanSend => Instance.EnableSendData.Value && Seasonal.SeasonalSession.IsActive;

		public ConfigEntry<bool> EnableSendData;
		public ConfigEntry<bool> IsHardcore;
		public ConfigEntry<bool> ShowPointsNotification;
		public ConfigEntry<bool> ShowExperienceNotification;
		public ConfigEntry<bool> ModCasualMode;
		public ConfigEntry<bool> EnableModSupport;
		public ConfigEntry<int> ConnectionTimeout;
		public ConfigEntry<string> PhpEndpoint;
		public ConfigEntry<string> PhpPath;
		public ConfigEntry<int> SupportInRaidConnectionTimer;

#if DEBUG
		public ConfigEntry<bool> Debug;
#endif
#if DEBUG || BETA
		public ConfigEntry<bool> DebugLogsEnabled;
#endif

		private Settings(ConfigFile configFile)
		{
			EnableSendData = configFile.Bind(
				"1. Settings", 
				"Is Sending Data", 
				true, 
				new ConfigDescription(
					"When disable, stops sending your scores and statistics to the leaderboard server",
					null, 
					new ConfigurationAttributes
					{
						Order = 8
					}));
			
			IsHardcore = configFile.Bind(
				"1. Settings", 
				"Hardcore mode", 
				false, 
				new ConfigDescription(
					"Enabling this will switch you to a Hardcore Mode.\n You will still be ranked in the leaderboard and your stats will count towards its progress.\n You'll follow the same leaderboard restrictions (plus be allowed to use only whitelisted mods), have access to raid history and your profile like usual.\n DANGER - Once you played with this ON - YOU CANT REVERSE IT.",
					null, 
					new ConfigurationAttributes
					{
						Order = 8
					}));
			
			ShowPointsNotification = configFile.Bind(
				"1. Settings", 
				"Show LC Notification", 
				true, 
				new ConfigDescription(
					"When turned on, display a notification about the issuance of leaderboard points at the end of the raid.",
					null, 
					new ConfigurationAttributes
					{
						Order = 7
					}));
			
			ShowExperienceNotification = configFile.Bind(
				"1. Settings", 
				"Show BattlePass EXP Notification", 
				true, 
				new ConfigDescription(
					"When turned on, display a notification about the issuance of leaderboard experience at the end of the raid.",
					null, 
					new ConfigurationAttributes
					{
						Order = 6
					}));

			ModCasualMode = configFile.Bind(
				"1. Settings", 
				"Casual mode", 
				false, 
				new ConfigDescription(
					"Enabling this will switch you to a Casual Mode.\n You will not be ranked in the leaderboard and your stats won't count towards its progress.\n You'll be free off any leaderboard restrictions (except reasonable ones), have access to raid history and your profile like usual.\n DANGER - Once you played with this ON - YOU CANT GET BACK INTO RANKING.",
					null, 
					new ConfigurationAttributes
					{
						Order = 5
					}));
			
			EnableModSupport = configFile.Bind(
				"1. Settings", 
				"Mod Support", 
				true, 
				new ConfigDescription(
					"Enable mod support to send extra data for your profile\n Mod automatically detects mods that it supports\n Currently supports: \n Stattrack by AcidPhantasm (extra weapon stats at battlepass tab and weapon mastery)",
					null, 
					new ConfigurationAttributes
					{
						Order = 4
					}));

			ConnectionTimeout = configFile.Bind(
				"1. Settings", 
				"Connection Timeout", 
				10, 
				new ConfigDescription(
					"How long mod will be waiting for the response from Leaderboard API, in SECONDS",
					null,
					new ConfigurationAttributes
					{
						IsAdvanced = true
					}));
			
			PhpEndpoint = configFile.Bind(
				"1. Settings", 
				"SPTLB Server Endpoint", 
				"https://sptlb.katrinfoxvr.com", 
				new ConfigDescription(
					"DO NOT TOUCH UNLESS YOU KNOW WHAT YOU ARE DOING.\n Domain (or both subdomain + domain) used for requests",
					null, 
					new ConfigurationAttributes
					{
						Order = 2,
						IsAdvanced = true
					}));
			
			PhpPath = configFile.Bind(
				"1. Settings", 
				"Server Path", 
				"/api/main/", 
				new ConfigDescription(
					"DO NOT TOUCH UNLESS YOU KNOW WHAT YOU ARE DOING.\n Domain (or both subdomain + domain) used for requests",
					null, 
					new ConfigurationAttributes
					{
						Order = 1,
						IsAdvanced = true
					}));
			
			SupportInRaidConnectionTimer = configFile.Bind(
				"1. Settings", 
				"Support In Raid Connection Timer", 
				20, 
				new ConfigDescription(
					"Timer for requests in server for support status IN_RAID",
					null, 
					new ConfigurationAttributes
					{
						Order = 0,
						IsAdvanced = true
					}));

#if DEBUG
			Debug = configFile.Bind(
				"2. Debug",
				"Debug",
				true,
				new ConfigDescription("Developer toggle"));
#endif
#if DEBUG || BETA
			DebugLogsEnabled = configFile.Bind(
				"2. Debug",
				"Debug Logs Enabled",
				false,
				new ConfigDescription(
					"Enable advanced SPTLB debug logs in DEBUG/BETA builds",
					null,
					new ConfigurationAttributes
					{
						Order = 100
					}));
#endif
		}
		
		/// <summary>
		/// Init configs model
		/// </summary>
		/// <param name="configFile"></param>
		/// <returns></returns>
		public static Settings Create(ConfigFile configFile)
		{
			if (Instance != null)
			{
				return Instance;
			}
			return Instance = new Settings(configFile);
		}
	}
}
