using FFMpegCore.Enums;
using LiteDB;
using NetCord.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Lambdaniv;
internal static class LiteDbProvider
{
  private static readonly AppDbContext db = new("preferences.db");
  // is this actually how people use nosql???
  public static void SetPreferenceVoice(ulong userId, string voiceName)
  {
    UserPreference? current = db.UserPreferences.FindById(new BsonValue(unchecked((long)userId)));
    if (current != null)
    {
      current.VoiceName = voiceName;
      db.UserPreferences.Update(current);
      return;
    }
    current = new()
    {
      Id = unchecked((long)userId),
      VoiceName = voiceName,
    };
    db.UserPreferences.Insert(current);
  }
  public static void SetPreferencePitch(ulong userId, float pitch)
  {
    UserPreference? current = db.UserPreferences.FindById(new BsonValue(unchecked((long)userId)));
    if (current != null)
    {
      current.Pitch = pitch;
      db.UserPreferences.Update(current);
      return;
    }
    current = new()
    {
      Id = unchecked((long)userId),
      Pitch = pitch,
    };
    db.UserPreferences.Insert(current);
  }
  public static void SetPreferenceTempo(ulong userId, float tempo)
  {
    UserPreference? current = db.UserPreferences.FindById(new BsonValue(unchecked((long)userId)));
    if (current != null)
    {
      current.Tempo = tempo;
      db.UserPreferences.Update(current);
      return;
    }
    current = new()
    {
      Id = unchecked((long)userId),
      Tempo = tempo,
    };
    db.UserPreferences.Insert(current);
  }
  public static void SetPreferenceSpeed(ulong userId, float speed)
  {
    UserPreference? current = db.UserPreferences.FindById(new BsonValue(unchecked((long)userId)));
    if (current != null)
    {
      current.Tempo = speed;
      current.Pitch = speed;
      db.UserPreferences.Update(current);
      return;
    }
    current = new()
    {
      Id = unchecked((long)userId),
      Tempo = speed,
      Pitch = speed
    };
    db.UserPreferences.Insert(current);
  }
  public static UserPreference? GetUserPreference(ulong userId)
  {
    return db.UserPreferences.FindById(new BsonValue(unchecked((long)userId)));
  }
  public static GuildPreference? GetGuildPreference(ulong guildId)
  {
    return db.GuildPreferences.FindById(new BsonValue(unchecked((long)guildId)));
  }
  public static void SetGuildPreferenceTTSChannel(ulong guildId, ulong channelId)
  {
    GuildPreference? current = db.GuildPreferences.FindById(new BsonValue(unchecked((long)guildId)));
    if (current != null)
    {
      current.TTSChannel = unchecked((long)channelId);
      db.GuildPreferences.Update(current);
      return;
    }
    current = new()
    {
      Id = unchecked((long)guildId),
      TTSChannel = unchecked((long)channelId),
    };
    db.GuildPreferences.Insert(current);
  }
}