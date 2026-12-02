using NetCord;
using NetCord.Services.ApplicationCommands;
using System;
using System.Collections.Generic;
using System.Text;

namespace Lambdaniv.Aniv;

public class AnivCommands : ApplicationCommandModule<ApplicationCommandContext>
{
  [SlashCommand("aniv", "makes a mess", 
   Contexts = [InteractionContextType.DMChannel, InteractionContextType.Guild, InteractionContextType.BotDMChannel], 
   IntegrationTypes = [ApplicationIntegrationType.GuildInstall, ApplicationIntegrationType.UserInstall])]
  public static string Generate()
  {
    return AnivModel.MakeString();
  }
}
