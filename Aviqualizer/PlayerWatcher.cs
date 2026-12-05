using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Aviqualizer
{
    /// <summary>
    /// Reads what Windows is playing right now (Spotify, a browser, VLC …) through
    /// the system media transport controls, so the footer can show the track.
    /// </summary>
    public sealed class PlayerWatcher
    {
        public sealed class Track
        {
            public string Title { get; set; }
            public string Artist { get; set; }
            public string App { get; set; }
            public bool Playing { get; set; }
            public TimeSpan Position { get; set; }
            public TimeSpan Duration { get; set; }
            public byte[] Art { get; set; }
        }

        private GlobalSystemMediaTransportControlsSessionManager _manager;

        private async Task<GlobalSystemMediaTransportControlsSession> SessionAsync()
        {
            try
            {
                _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                return _manager?.GetCurrentSession();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Flips play/pause and returns the state the player ends up in. The session can
        /// keep reporting the old status for a moment after the request, so this waits
        /// for it to settle instead of handing back a stale answer.
        /// </summary>
        public async Task<bool> ToggleAsync()
        {
            GlobalSystemMediaTransportControlsSession session = await SessionAsync();
            if (session == null) return false;

            bool playing = IsPlaying(session);
            bool want = !playing;

            try
            {
                bool accepted = playing
                    ? await session.TryPauseAsync()
                    : await session.TryPlayAsync();
                if (!accepted) return playing;

                for (int i = 0; i < 10; i++)
                {
                    await Task.Delay(120);
                    if (IsPlaying(session) == want) return want;
                }

                return want;
            }
            catch
            {
                return playing;
            }
        }

        private static bool IsPlaying(GlobalSystemMediaTransportControlsSession session)
            => session.GetPlaybackInfo()?.PlaybackStatus
                == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

        public async Task<bool> StopAsync()
        {
            GlobalSystemMediaTransportControlsSession session = await SessionAsync();
            if (session == null) return false;
            try
            {
                return await session.TryStopAsync();
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> PreviousAsync()
        {
            GlobalSystemMediaTransportControlsSession session = await SessionAsync();
            if (session == null) return false;
            try
            {
                return await session.TrySkipPreviousAsync();
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> NextAsync()
        {
            GlobalSystemMediaTransportControlsSession session = await SessionAsync();
            if (session == null) return false;
            try
            {
                return await session.TrySkipNextAsync();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// The playhead alone: the timeline and the play state, without the media properties or
        /// the sleeve. Cheap enough to be asked a few times a second, which is what keeps the
        /// clock level with a browser that never ticks its own. <c>Updated</c> is when the
        /// player published that position: a browser publishes it as the video starts, and the
        /// position stays put from then on, so the publish time is what turns it into a clock.
        /// </summary>
        public async Task<(bool Playing, TimeSpan Position, DateTimeOffset Updated, TimeSpan Duration)> TimelineAsync()
        {
            try
            {
                GlobalSystemMediaTransportControlsSession session = await SessionAsync();
                if (session == null) return (false, TimeSpan.Zero, default, TimeSpan.Zero);

                GlobalSystemMediaTransportControlsSessionTimelineProperties timeline =
                    session.GetTimelineProperties();

                return (
                    session.GetPlaybackInfo()?.PlaybackStatus
                        == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    timeline?.Position ?? TimeSpan.Zero,
                    timeline?.LastUpdatedTime ?? default,
                    timeline?.EndTime ?? TimeSpan.Zero);
            }
            catch
            {
                return (false, TimeSpan.Zero, default, TimeSpan.Zero);
            }
        }

        public async Task<Track> ReadAsync()
        {
            try
            {
                _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

                GlobalSystemMediaTransportControlsSession session = _manager?.GetCurrentSession();
                if (session == null) return null;

                GlobalSystemMediaTransportControlsSessionMediaProperties props =
                    await session.TryGetMediaPropertiesAsync();

                string title = props?.Title ?? string.Empty;
                string artist = props?.Artist ?? string.Empty;
                if (title.Length == 0 && artist.Length == 0) return null;

                GlobalSystemMediaTransportControlsSessionTimelineProperties timeline =
                    session.GetTimelineProperties();

                var track = new Track
                {
                    Title = title,
                    Artist = artist,
                    App = session.SourceAppUserModelId ?? string.Empty,
                    Playing = session.GetPlaybackInfo()?.PlaybackStatus
                        == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    Position = timeline?.Position ?? TimeSpan.Zero,
                    Duration = timeline?.EndTime ?? TimeSpan.Zero,
                };

                if (track.Artist.Length == 0 && track.App.Length > 0)
                    track.Artist = Path.GetFileNameWithoutExtension(track.App);

                if (props?.Thumbnail != null)
                {
                    using IRandomAccessStreamWithContentType stream = await props.Thumbnail.OpenReadAsync();
                    using var buffer = new MemoryStream();
                    await stream.AsStreamForRead().CopyToAsync(buffer);
                    if (buffer.Length > 0) track.Art = buffer.ToArray();
                }

                return track;
            }
            catch
            {
                // no media session, or the player refused: the bar just stays idle
                return null;
            }
        }
    }
}
