using System.Text;
using p4g64.lib.interfaces;
using p4g64.lib.interfaces.Meta;
using Reloaded.Hooks.Definitions;
using SubtitlesParser.Classes.Writers;
using static p4g64.subtitleSetter.Utils;

namespace p4g64.subtitleSetter;

public unsafe class SubtitleHook
{
    private IP4GLib _p4gLib;
    private Dictionary<Language, Dictionary<int, Subtitles>> _subtitles = new();

    private IHook<LoadSubtitlesDelegate>? _loadSubtitlesHook;
    private nint _loadSubtitlesAddress;
    private SetCurrentSubtitleText _setCurrentSubtitleText;

    private Subtitles.NativeSubtitles** _currentSubtitles;
    private nuint* _subtitleDrawFunc;

    internal SubtitleHook(IReloadedHooks hooks, IP4GLib p4gLib)
    {
        _p4gLib = p4gLib;

        SigScan("48 89 5C 24 ?? 57 48 83 EC 20 48 63 D9 48 89 D7", "LoadSubtitles",
            address =>
            {
                _loadSubtitlesAddress = address;
                _loadSubtitlesHook = hooks.CreateHook<LoadSubtitlesDelegate>(LoadSubtitles, address).Activate();
            });

        SigScan("40 55 48 83 EC 20 48 89 5C 24 ?? 48 8B D9 48 8D 0D ?? ?? ?? ?? E8 ?? ?? ?? ??",
            "SetCurrentSubtitleText",
            address => { _setCurrentSubtitleText = hooks.CreateWrapper<SetCurrentSubtitleText>(address, out _); });

        SigScan("48 89 0D ?? ?? ?? ?? 48 85 C9 74 ?? 48 8B 49 ??", "CurrentSubtitlesPtr", address =>
        {
            _currentSubtitles = (Subtitles.NativeSubtitles**)GetGlobalAddress(address + 3);
            LogDebug($"Found CurrentSubtitles at 0x{(nuint)_currentSubtitles:X}");

            _subtitleDrawFunc = (nuint*)GetGlobalAddress(address + 19);
            LogDebug($"Found SubtitleDrawFunc at 0x{(nuint)_subtitleDrawFunc:X}");
        });
    }

    internal void RegisterSubtitles(int movieId, Language language, Subtitles subtitles)
    {
        if (!_subtitles.TryGetValue(language, out var langSubtitles))
        {
            langSubtitles = new Dictionary<int, Subtitles>();
            _subtitles.Add(language, langSubtitles);
        }

        langSubtitles[movieId] = subtitles;
    }

    /// <summary>
    /// Dumps the game's existing subtitles to srt files
    /// </summary>
    /// <param name="language">The language to dump the subtitles from</param>
    /// <param name="encoding">The encoding to use when reeading the subtitles from memory</param>
    /// <param name="dir">The path to put the srt files in</param>
    internal void DumpSubtitles(Language language, Encoding encoding, string dir)
    {
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
        
        var subtitleWriter = new SrtWriter();
        
        // Subtitles are in a switch case in order
        var subtitleSwitchAddress = _loadSubtitlesAddress + 86;

        var subtitlePtrs =
            (Subtitles.NativeSubtitles**)(*(int*)(subtitleSwitchAddress + ((int)language * 10) + 4) + BaseAddress) ;
        Log($"Found {language} subtitles array at 0x{(nuint)subtitlePtrs:X}");

        for (int i = 0; i < 0x2c; i++)
        {
            var nativeSubtitle = subtitlePtrs[i];
            if (nativeSubtitle == null)
            {
                continue;
            }
            
            var srtName = $"P4CT{i:000}.srt";
            if (i == 43)
            {
                srtName = "P4CTOP3.srt";
            } else if (i == 21)
            {
                srtName = "P4CTOP1.srt";
            }
            var srtFilePath = Path.Combine(dir, srtName);
            
            var subtitles = new Subtitles(nativeSubtitle, encoding);
            using var srtStream = new FileStream(srtFilePath, FileMode.Create);
            subtitleWriter.WriteStream(srtStream, subtitles.SubtitleItems);
            Log($"Wrote {language} subtitles for movie {i} to '{srtFilePath}'");
        }
    }

    private void LoadSubtitles(int movieId, nuint drawFunc)
    {
        var language = _p4gLib.Meta.Language;
        LogDebug($"Loading subtitles for movie {movieId} with language {language}");

        if (_subtitles.TryGetValue(language, out var langSubtitles) &&
            langSubtitles.TryGetValue(movieId, out var movieSubtitle))
        {
            Log($"Replacing subtitles for movie {movieId}");
            var nativeSubtitle = movieSubtitle.GetNativeSubtitles();
            *_subtitleDrawFunc = drawFunc;
            *_currentSubtitles = nativeSubtitle;
            _setCurrentSubtitleText(nativeSubtitle->Text);
        }
        else
        {
            LogDebug($"Using original function for movie {movieId}");
            _loadSubtitlesHook!.OriginalFunction(movieId, drawFunc);
        }
    }

    private delegate void LoadSubtitlesDelegate(int movieId, nuint drawFunc);

    private delegate void SetCurrentSubtitleText(byte* text);
}