using System.ComponentModel;
using p4g64.subtitleSetter.Template.Configuration;

namespace p4g64.subtitleSetter.Configuration;

public class Config : Configurable<Config>
{
    [DisplayName("Dump Subtitles")]
    [Description("Dumps the game's existing subtitles to srt files in the SubtitleDumps folder of this mod")]
    [DefaultValue(false)]
    public bool DumpSubtitles { get; set; } = false;
    
    [DisplayName("Debug Mode")]
    [Description("Logs additional information to the console that is useful for debugging.")]
    [DefaultValue(false)]
    public bool DebugEnabled { get; set; } = false;
}

/// <summary>
/// Allows you to override certain aspects of the configuration creation process (e.g. create multiple configurations).
/// Override elements in <see cref="ConfiguratorMixinBase"/> for finer control.
/// </summary>
public class ConfiguratorMixin : ConfiguratorMixinBase
{
    // 
}