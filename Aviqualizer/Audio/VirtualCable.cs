using System;

namespace Aviqualizer.Audio
{
    /// <summary>
    /// Spots virtual audio cables (VB-CABLE, VoiceMeeter) and other virtual
    /// endpoints (FxSound's own driver) among the endpoints, and maps a cable's
    /// playback side to its recording side.
    ///
    /// The cable is what lets Aviqualizer sit inside the Windows audio path: apps
    /// play into the cable's playback endpoint, the app captures the cable's
    /// recording endpoint, and nothing reaches the speakers unprocessed.
    /// </summary>
    internal static class VirtualCable
    {
        private static readonly string[] Markers =
        {
            "cable input", "cable output", "voicemeeter", "vb-audio",
            "virtual cable", "virtual audio cable", "fxsound",
            // the cable's playback side may be renamed to the app's own name
            "aviqualizer"
        };

        public static bool IsVirtual(string friendlyName)
        {
            if (string.IsNullOrWhiteSpace(friendlyName)) return false;

            foreach (string marker in Markers)
            {
                if (friendlyName.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// "CABLE Input (VB-Audio Virtual Cable)" -> "CABLE Output (VB-Audio Virtual Cable)",
        /// "VoiceMeeter Input (...)" -> "VoiceMeeter Output (...)".
        /// Returns null when the name has no playback/recording pairing in it.
        /// </summary>
        public static string RecordingPeerName(string renderName)
        {
            if (string.IsNullOrWhiteSpace(renderName)) return null;

            int index = renderName.IndexOf("input", StringComparison.OrdinalIgnoreCase);
            if (index < 0) return null;

            return renderName.Substring(0, index) + "Output" + renderName.Substring(index + 5);
        }

        /// <summary>
        /// VB-CABLE also registers a 16-channel side ("CABLE In 16ch") next to the
        /// stereo pair. It has no stereo recording peer, cannot be rendered to, and
        /// must never be treated as a cable route.
        /// </summary>
        public static bool IsWide(string friendlyName)
        {
            // the driver spells it both "CABLE In 16ch" and "CABLE In 16 Ch"
            return !string.IsNullOrWhiteSpace(friendlyName)
                && friendlyName.Replace(" ", string.Empty)
                    .IndexOf("16ch", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// The recording side of a plain stereo cable. Used when the playback side
        /// has been renamed, so no Input/Output token is left to pair on.
        /// </summary>
        public static bool IsCableOutput(string friendlyName)
        {
            if (string.IsNullOrWhiteSpace(friendlyName)) return false;
            if (IsWide(friendlyName)) return false;

            return friendlyName.IndexOf("cable output", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
