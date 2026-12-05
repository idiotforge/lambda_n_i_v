using FFMpegCore.Enums;
using NetCord;
using NetCord.Gateway;
using NetCord.Gateway.Voice;
using NetCord.Logging;
using NetCord.Rest;
using NetCord.Services;
using NetCord.Services.ApplicationCommands;
using NetCord.Services.Commands;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;

namespace Lambdaniv.TTS;

public class TTSCommands : ApplicationCommandModule<ApplicationCommandContext>
{
  static ConcurrentDictionary<ulong, VoiceInstance> voiceInstances = [];

  bool VoiceInstanceExists(ulong guildId)
  {
    if (!voiceInstances.TryGetValue(guildId, out var voiceInstance) || voiceInstance is null)
    {
      Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "not connected."
        ).WithFlags(MessageFlags.Ephemeral)));
      return false;
    }
    return true;
  }
  bool GuildExists()
  {
    if (Context.Guild is null)
    {
      Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "the bot isn't in this guild"
        ).WithFlags(MessageFlags.Ephemeral)));
      return false;
    }
    return true;
  }
  [SlashCommand("join", "joins the user's current voice channel",
    Contexts = [InteractionContextType.Guild],
    IntegrationTypes = [ApplicationIntegrationType.GuildInstall]
    )]
  public async void Join(
    [SlashCommandParameter(Name = "vc", Description = "[Optional] the voice channel to join", AllowedChannelTypes = [ChannelType.VoiceGuildChannel])] IVoiceGuildChannel? channel = null
    )
  {
    try
    {

      if (!GuildExists())
      {
        return;
      }
      Guild guild = Context.Guild!;

      var user = Context.User;

      ulong channelId;
      if (channel is not null)
      {
        channelId = channel.Id;
      }
      else if (guild.VoiceStates.TryGetValue(user.Id, out var voiceState))
      {
        channelId = voiceState.ChannelId.GetValueOrDefault();
      }
      else
      {
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          "have you tried connecting to a vc first? if you dont wanna, that's ok! just specify the vc parameter"
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }

      var guildId = guild.Id;

      if (!voiceInstances.TryAdd(guildId, null))
      {
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          "already connected btw..."
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }

      VoiceClient? voiceClient;
      try
      {
        voiceClient = await Context.Client.JoinVoiceChannelAsync(guildId, channelId, new());
      }
      catch (TimeoutException)
      {
        voiceInstances.TryRemove(item: new(guildId, null));

        await Context.Client.UpdateVoiceStateAsync(new(guildId, null));
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          "timed out while connecting! are the servers chugging?"
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }

      VoiceInstance voiceInstance = new(voiceClient);

      if (!voiceInstances.TryUpdate(guildId, voiceInstance, null))
      {
        voiceInstance.Dispose();

        await Context.Client.UpdateVoiceStateAsync(new(guildId, null));
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          "something went horribly wrong"
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }

      voiceClient.Disconnect += args =>
      {
        if (args.Reconnect)
          return default;

        if (voiceInstances.TryRemove(item: new(guildId, voiceInstance)))
          voiceInstance.Dispose();

        return default;
      };
      voiceClient.Ready += () =>
      {
        voiceInstance.Ready = true;
        return default;
      };

      try
      {
        await voiceClient.StartAsync();
      }
      catch
      {
        if (voiceInstances.TryRemove(item: new(guildId, voiceInstance)))
        {
          voiceInstance.Dispose();

          await Context.Client.UpdateVoiceStateAsync(new VoiceStateProperties(guildId, null));
        }
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          "couldn't start voiceClient please try again"
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
      await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "yo waddup"
        )));
      return;
    }
    catch { return; }
  }
  public static async void Play(ulong guildId, TTSSource source)
  {
    if (!voiceInstances.TryGetValue(guildId, out var voiceInstance) || voiceInstance is null)
    {
      return;
    }
    voiceInstance.EnqueueAndPlay(source);
  }
  [SlashCommand("play", "plays contents of a file/url",
    Contexts = [InteractionContextType.Guild],
    IntegrationTypes = [ApplicationIntegrationType.GuildInstall]
    )]
  public async void PlayFile(
    [SlashCommandParameter(Name = "url", Description = "URL to play")] string? url = null,
    [SlashCommandParameter(Name = "attachment", Description = "a file to play")] Attachment? attachment = null
    )
  {
    bool addedToQueue = false;
    if (!GuildExists())
    {
      return;
    }
    ulong guildId = Context.Guild!.Id;
    if (!VoiceInstanceExists(guildId))
    {
      return;
    }
    if (url is not null)
    {
      if (url.StartsWith("https://"))
      {
        Play(guildId, new WebSource(url));
        addedToQueue = true;
      }
    }
    else if (attachment is not null)
    {
      if (attachment.ContentType?.StartsWith("audio") == true
        || attachment.ContentType?.StartsWith("video") == true
        )
      {
        Play(guildId, new WebSource(attachment.ProxyUrl));
        addedToQueue = true;
      }
    }
    if (addedToQueue)
    {
      await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "added to queue"
        )));
      return;
    }
    await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
      "cant play that"
      ).WithFlags(MessageFlags.Ephemeral)));
  }
  [SlashCommand("yt", "plays audio via ytdlp (note that it takes ~5 seconds for youtube to respond)",
    Contexts = [InteractionContextType.Guild],
    IntegrationTypes = [ApplicationIntegrationType.GuildInstall]
    )]
  public async void PlayYT(
    [SlashCommandParameter(Name = "url", Description = "a youtube link")] string url
    )
  {
    if (!GuildExists())
    {
      return;
    }
    ulong guildId = Context.Guild!.Id;
    if (!VoiceInstanceExists(guildId))
    {
      return;
    }
    if (url.Contains("youtube.com") || url.Contains("youtu.be"))
    {
      Play(guildId, new YTSource(url));
      await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "added to queue"
        )));
      return;
    }
    await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
      "doesn't seem to be a valid youtube link"
      ).WithFlags(MessageFlags.Ephemeral)));
  }
  [SlashCommand("skip", "skips the entire queue",
    Contexts = [InteractionContextType.Guild],
    IntegrationTypes = [ApplicationIntegrationType.GuildInstall]
    )]
  public async void Skip()
  {
    ulong guildId = Context.Guild!.Id;
    if (!VoiceInstanceExists(guildId))
    {
      return;
    }
    if (!voiceInstances.TryGetValue(guildId, out var voiceInstance) || voiceInstance is null)
    {
      return;
    }

    if (voiceInstance.IsPlaying())
    {
      voiceInstance.Skip();
      await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "skipping allat"
        )));
      return;
    }
    else
    {
      await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "what are you even trying to skip?"
        ).WithFlags(MessageFlags.Ephemeral)));
      return;
    }
  }
  public static bool IsConnected(ulong guildId) => voiceInstances.ContainsKey(guildId);
  [SlashCommand("voice", "Change how your tts sounds")]
  public class VoiceCommands : ApplicationCommandModule<ApplicationCommandContext>
  {
    [SubSlashCommand("pitch", "the pitch of your voice")]
    public class PitchModule : ApplicationCommandModule<ApplicationCommandContext>
    {
      [SubSlashCommand("get", "get the current pitch")]
      public async void Get()
      {
        float pitch = 1;
        UserPreference? userPreference = LiteDbProvider.GetUserPreference(Context.User.Id);
        if (userPreference != null)
        {
          pitch = userPreference.Pitch;
        }
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          $"your pitch is {pitch}"
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
      [SubSlashCommand("set", "set pitch")]
      public async void Set(
        [SlashCommandParameter(Name = "pitch", Description = "Value from 0.5 to 3", MinValue = 0.5, MaxValue = 3)] float pitch = 1f
        )
      {
        LiteDbProvider.SetPreferencePitch(Context.User.Id, pitch);
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
            $"set your pitch to {pitch}"
            ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
    }
    [SubSlashCommand("tempo", "the tempo of your voice")]
    public class TempoModule : ApplicationCommandModule<ApplicationCommandContext>
    {
      [SubSlashCommand("get", "get the current tempo")]
      public async void Get()
      {
        float tempo = 1;
        UserPreference? userPreference = LiteDbProvider.GetUserPreference(Context.User.Id);
        if (userPreference != null)
        {
          tempo = userPreference.Tempo;
        }
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          $"your tempo is {tempo}"
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
      [SubSlashCommand("set", "set tempo")]
      public async void Set(
        [SlashCommandParameter(Name = "tempo", Description = "Value from 0.5 to 3", MinValue = 0.5, MaxValue = 3)] float tempo = 1f
        )
      {
        LiteDbProvider.SetPreferenceTempo(Context.User.Id, tempo);
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
            $"set your tempo to {tempo}"
            ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
    }
    [SubSlashCommand("speed", "the speed of your voice")]
    public class SpeedModule : ApplicationCommandModule<ApplicationCommandContext>
    {
      [SubSlashCommand("get", "get the current speed")]
      public async void Get()
      {
        float speed = 1;
        UserPreference? userPreference = LiteDbProvider.GetUserPreference(Context.User.Id);
        if (userPreference != null)
        {
          speed = (userPreference.Pitch + userPreference.Tempo) / 2;
        }
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          $"your speed is {speed}"
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
      [SubSlashCommand("set", "set speed")]
      public async void Set(
        [SlashCommandParameter(Name = "speed", Description = "Value from 0.5 to 3", MinValue = 0.5, MaxValue = 3)] float speed = 1f
        )
      {
        LiteDbProvider.SetPreferenceSpeed(Context.User.Id, speed);
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
            $"set your speed to {speed}"
            ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
    }
    [SubSlashCommand("name", "the name of your voice")]
    public class VoiceNameModule : ApplicationCommandModule<ApplicationCommandContext>
    {
      [SubSlashCommand("get", "get the voice name")]
      public async void Get()
      {
        string name = "en_us_002";
        UserPreference? userPreference = LiteDbProvider.GetUserPreference(Context.User.Id);
        if (userPreference != null)
        {
          name = userPreference.VoiceName;
        }
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
          $"your voice name is {name}"
          ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
      [SubSlashCommand("set", "set voice name")]
      public async void Set(
        [SlashCommandParameter(Name = "name1", Description = "Page 1")] TTSConfig.Voice1 name1 = TTSConfig.Voice1.en_us_002,
        [SlashCommandParameter(Name = "name2", Description = "Page 2")] TTSConfig.Voice2? name2 = null,
        [SlashCommandParameter(Name = "name3", Description = "Page 3")] TTSConfig.Voice3? name3 = null,
        [SlashCommandParameter(Name = "name4", Description = "Page 4")] TTSConfig.Voice4? name4 = null
        )
      {
        string voice = name1.ToString();
        if (name2 is not null)
        {
          voice = name2.ToString()!;
        }
        else if (name3 is not null)
        {
          voice = name3.ToString()!;
        }
        else if (name4 is not null)
        {
          voice = name4.ToString()!;
        }
        LiteDbProvider.SetPreferenceVoice(Context.User.Id, voice);
        await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
            $"set your voice to {voice}"
            ).WithFlags(MessageFlags.Ephemeral)));
        return;
      }
    }
  }
  [SlashCommand("kill", "makes the bot leave it's current vc", 
    Contexts = [InteractionContextType.Guild],
    IntegrationTypes = [ApplicationIntegrationType.GuildInstall]
    )]
  public async void Kill()
  {
    if (!GuildExists())
    {
      return;
    }
    ulong guildId = Context.Guild!.Id;
    if (!voiceInstances.TryGetValue(guildId, out var voiceInstance) || voiceInstance is null)
    {
      await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "not connected but will try anyway"
        ).WithFlags(MessageFlags.Ephemeral)));
      try
      {
        await Context.Client.UpdateVoiceStateAsync(new VoiceStateProperties(guildId, null));
      }
      catch { }
      return;
    }

    if (voiceInstances.TryRemove(item: new(guildId, voiceInstance)))
    {
      try
      {
        await voiceInstance.Client.CloseAsync();
      }
      finally
      {
        voiceInstance.Dispose();
        await Context.Client.UpdateVoiceStateAsync(new VoiceStateProperties(guildId, null));
      }
    }
    await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
      "λ_n_i_v fell out of the world"
      )));
  }
  [SlashCommand("speakthis", "makes the tts speak this channel's messages",
    Contexts = [InteractionContextType.Guild],
    IntegrationTypes = [ApplicationIntegrationType.GuildInstall]
    )]
  public async void SpeakThis()
  {
    if (!GuildExists())
    {
      return;
    }
    if (Context.Channel is not { } channel)
    {
      await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        "channel is invalid"
        ).WithFlags(MessageFlags.Ephemeral)));
      return;
    }
    ulong guildId = Context.Guild!.Id;
    ulong channelId = channel.Id;
    if (LiteDbProvider.GetGuildPreference(guildId) is not { } guildPreference)
    {
      LiteDbProvider.SetGuildPreferenceTTSChannel(guildId, channelId);
    }
    else if (unchecked((ulong)guildPreference.TTSChannel) == channelId)
    {
      await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
        $"no longer reading <#{channelId}> for tts"
        )));
      LiteDbProvider.SetGuildPreferenceTTSChannel(guildId, 0ul);
      return;
    }
    LiteDbProvider.SetGuildPreferenceTTSChannel(guildId, channelId);
    await Context.Interaction.SendResponseAsync(InteractionCallback.Message(new InteractionMessageProperties().WithContent(
      $"reading <#{channelId}> for tts"
      )));
    return;
  }
}
