using MARS.Shared.Constants.YouTube;

namespace MARS.Shared.Constants.YouTube;

public static class UserscriptTemplateConstants
{
    public const string LoaderVersion = "2.1.0";

    public const string DefaultBody = """
(function () {
  'use strict';
  if (!playbackSite) {
    return;
  }
  var trackEndpoint = '/api/SoundRequest/userscript/browser-track';
  var winnerStorageKey = 'mars_browser_track_winner';
  var tabStorageKey = 'mars_browser_track_tab_id';
  var keepaliveMs = 10000;
  var reconcileMs = 1500;
  var winnerStaleMs = 35000;
  var reportTimeoutMs = 5000;
  var tabId = loadTabId();
  var activePlaying = false;
  var currentTrackKey = '';
  var startedAt = 0;
  var isWinner = false;
  var lastSentPlaying = false;
  var lastSentKey = '';
  var lastSentStartedAt = 0;
  var lastReportAt = 0;
  var lastMetadata = null;
  var lastPosition = 0;

  function randomToken() {
    return Math.random().toString(36).slice(2) + Math.random().toString(36).slice(2);
  }

  function loadTabId() {
    var existing = '';
    try {
      existing = sessionStorage.getItem(tabStorageKey) || '';
    } catch (e) {}
    if (existing) {
      return existing;
    }
    var generated = 'mars-' + Date.now().toString(36) + '-' + randomToken().slice(0, 16);
    try {
      sessionStorage.setItem(tabStorageKey, generated);
    } catch (e) {}
    return generated;
  }

  function cleanText(value, maxLength) {
    var text = String(value === undefined || value === null ? '' : value)
      .replace(/[\u0000-\u001f\u007f]+/g, ' ')
      .replace(/\s+/g, ' ')
      .trim();
    if (maxLength && text.length > maxLength) {
      text = text.slice(0, maxLength);
    }
    return text;
  }

  function normalizeHttpUrl(value, base) {
    var text = cleanText(value, 2048);
    if (!text) {
      return null;
    }
    try {
      if (typeof URL === 'function') {
        var resolved = new URL(text, base || location.href);
        if (resolved.protocol === 'http:' || resolved.protocol === 'https:') {
          return resolved.href;
        }
        return null;
      }
    } catch (e) {
      return null;
    }
    if (text.indexOf('//') === 0) {
      text = 'https:' + text;
    } else if (text.charAt(0) === '/' && base) {
      try {
        var anchor = document.createElement('a');
        anchor.href = base;
        text = anchor.protocol + '//' + anchor.host + text;
      } catch (e) {
        return null;
      }
    }
    if (/^https?:\/\//i.test(text)) {
      return text;
    }
    return null;
  }

  function parseArtworkSize(sizes) {
    var match = String(sizes || '').match(/(\d+)\s*[xX]\s*(\d+)/);
    if (!match) {
      return 0;
    }
    return parseInt(match[1], 10) * parseInt(match[2], 10);
  }

  function pickBestArtwork(artwork) {
    if (!artwork || typeof artwork.length !== 'number') {
      return null;
    }
    var best = null;
    var bestScore = -1;
    for (var i = 0; i < artwork.length; i++) {
      var entry = artwork[i];
      var raw = entry && typeof entry === 'object' ? (entry.src || entry.url || entry.href) : entry;
      var url = normalizeHttpUrl(raw);
      if (!url) {
        continue;
      }
      var score = entry && typeof entry === 'object' ? parseArtworkSize(entry.sizes) : 0;
      if (best === null || score > bestScore || (score === bestScore && score === 0)) {
        best = url;
        bestScore = score;
      }
    }
    return best;
  }

  function extractBackgroundImageUrl(value) {
    var match = String(value || '').match(/url\(\s*(['"]?)(.*?)\1\s*\)/i);
    if (!match) {
      return null;
    }
    return normalizeHttpUrl(match[2]);
  }

  function elementImageUrl(element) {
    if (!element) {
      return null;
    }
    try {
      if (element.tagName && String(element.tagName).toLowerCase() === 'img') {
        return normalizeHttpUrl(element.currentSrc || element.src || element.getAttribute('src'));
      }
      var background = '';
      try {
        if (window.getComputedStyle) {
          background = window.getComputedStyle(element, null).backgroundImage || '';
        }
      } catch (e) {}
      if (!background && element.style) {
        background = element.style.backgroundImage || '';
      }
      var fromBackground = extractBackgroundImageUrl(background);
      if (fromBackground) {
        return fromBackground;
      }
      var inlineStyle = element.getAttribute ? element.getAttribute('style') : '';
      var fromInline = extractBackgroundImageUrl(inlineStyle);
      if (fromInline) {
        return fromInline;
      }
      var image = element.querySelector ? element.querySelector('img') : null;
      if (image) {
        return normalizeHttpUrl(image.currentSrc || image.src || image.getAttribute('src'));
      }
    } catch (e) {}
    return null;
  }

  function firstElement(selectors) {
    for (var i = 0; i < selectors.length; i++) {
      try {
        var element = document.querySelector(selectors[i]);
        if (element) {
          return element;
        }
      } catch (e) {}
    }
    return null;
  }

  function firstImageFromSelectors(selectors) {
    for (var i = 0; i < selectors.length; i++) {
      try {
        var element = document.querySelector(selectors[i]);
        var url = elementImageUrl(element);
        if (url) {
          return url;
        }
      } catch (e) {}
    }
    return null;
  }

  function getMetaContent(name) {
    var element = firstElement([
      'meta[property="' + name + '"]',
      'meta[name="' + name + '"]'
    ]);
    return element ? cleanText(element.getAttribute('content'), 2048) : '';
  }

  function getMediaSession() {
    try {
      return typeof navigator !== 'undefined' && navigator.mediaSession ? navigator.mediaSession : null;
    } catch (e) {
      return null;
    }
  }

  function getMediaSessionPlaybackState() {
    try {
      var session = getMediaSession();
      return session && typeof session.playbackState === 'string'
        ? session.playbackState.toLowerCase()
        : '';
    } catch (e) {
      return '';
    }
  }

  function getMediaSessionMetadata() {
    try {
      var session = getMediaSession();
      var metadata = session && session.metadata ? session.metadata : null;
      if (!metadata) {
        return null;
      }
      return {
        title: cleanText(metadata.title, 300),
        artist: cleanText(metadata.artist, 300),
        album: cleanText(metadata.album, 300),
        artworkUrl: pickBestArtwork(metadata.artwork)
      };
    } catch (e) {
      return null;
    }
  }

  function findPlayingMedia() {
    var elements = [];
    try {
      var nodes = document.querySelectorAll('video, audio');
      for (var i = 0; i < nodes.length; i++) {
        elements.push(nodes[i]);
      }
    } catch (e) {}
    for (var j = 0; j < elements.length; j++) {
      try {
        if (!elements[j].paused && !elements[j].ended) {
          return elements[j];
        }
      } catch (e) {}
    }
    return null;
  }

  function hasMediaElements() {
    try {
      return document.querySelectorAll('video, audio').length > 0;
    } catch (e) {
      return false;
    }
  }

  function isSitePlaying(activeMedia) {
    if (activeMedia) {
      return true;
    }
    var state = getMediaSessionPlaybackState();
    if (playbackSite === 'soundcloud') {
      var playControl = firstElement(['.playControl.playing']);
      if (playControl && !hasMediaElements() && state !== 'paused') {
        return true;
      }
    }
    return !hasMediaElements() && state === 'playing';
  }

  function getMediaPositionAndDuration(media) {
    var position = 0;
    var duration = null;
    if (media) {
      try {
        var current = Number(media.currentTime);
        if (isFinite(current) && current >= 0) {
          position = current;
        }
        var total = Number(media.duration);
        if (isFinite(total) && total > 0) {
          duration = total;
        }
      } catch (e) {}
    }
    return { position: position, duration: duration };
  }

  function normalizePosition(value) {
    var number = Number(value);
    if (!isFinite(number) || number < 0) {
      return 0;
    }
    return Math.floor(number * 100) / 100;
  }

  function normalizeDuration(value) {
    var number = Number(value);
    if (!isFinite(number) || number <= 0) {
      return null;
    }
    return number;
  }

  function parseTimeText(value) {
    var text = cleanText(value);
    if (!text) {
      return null;
    }
    var match = text.match(/(\d+(?::\d+){1,2})/);
    if (!match) {
      var numeric = Number(text);
      return isFinite(numeric) && numeric >= 0 ? numeric : null;
    }
    var parts = match[1].split(':');
    var seconds = 0;
    for (var i = 0; i < parts.length; i++) {
      seconds = seconds * 60 + parseInt(parts[i], 10);
    }
    return isFinite(seconds) && seconds >= 0 ? seconds : null;
  }

  function isGenericYoutubeTitle(title) {
    var lower = cleanText(title).toLowerCase();
    return !lower || lower === 'youtube' || lower === 'youtube music' || lower === 'youtube premium';
  }

  function isGenericSoundCloudTitle(title) {
    var lower = cleanText(title).toLowerCase();
    return (
      !lower ||
      lower === 'soundcloud' ||
      lower === 'stream and discover more online music'
    );
  }

  function isYandexPageTitle(title) {
    var text = cleanText(title).toLowerCase();
    if (!text) {
      return true;
    }
    var pageTitle = cleanText(document.title).toLowerCase();
    if (pageTitle && text === pageTitle) {
      return true;
    }
    if (
      text === 'яндекс музыка' ||
      text === 'yandex music' ||
      text === 'yandex music beta' ||
      text === 'радио' ||
      text === 'radio' ||
      text === 'unknown' ||
      text === 'неизвестно' ||
      text === '---'
    ) {
      return true;
    }
    if (/^радио[\s:—–-]/i.test(text) || /^radio[\s:—–-]/i.test(text)) {
      return true;
    }
    return false;
  }

  function sameTrackTitle(left, right) {
    var a = cleanText(left).toLowerCase();
    var b = cleanText(right).toLowerCase();
    return !!(a && b && a === b);
  }

  function extractYoutubeVideoId() {
    try {
      var href = String(location.href || '');
      var match = href.match(/[?&]v=([A-Za-z0-9_-]{6,})/);
      if (match) {
        return match[1];
      }
      match = href.match(/\/(?:shorts|live|embed)\/([A-Za-z0-9_-]{6,})/);
      if (match) {
        return match[1];
      }
    } catch (e) {}
    try {
      var ogUrl = getMetaContent('og:url');
      var ogMatch = ogUrl.match(/[?&]v=([A-Za-z0-9_-]{6,})/);
      if (ogMatch) {
        return ogMatch[1];
      }
      var canonical = firstElement(['link[rel="canonical"]']);
      if (canonical) {
        var canonicalHref = canonical.href || canonical.getAttribute('href') || '';
        var canonicalMatch = String(canonicalHref).match(/[?&]v=([A-Za-z0-9_-]{6,})/);
        if (canonicalMatch) {
          return canonicalMatch[1];
        }
      }
      var meta = firstElement(['meta[itemprop="videoId"]']);
      if (meta && meta.getAttribute('content')) {
        return cleanText(meta.getAttribute('content'));
      }
    } catch (e) {}
    try {
      var media = document.querySelector('video, audio');
      var source = media ? media.currentSrc || media.src || '' : '';
      var sourceMatch = String(source).match(/[?&]v=([A-Za-z0-9_-]{6,})/);
      if (sourceMatch) {
        return sourceMatch[1];
      }
    } catch (e) {}
    return '';
  }

  function getYoutubeTrackUrl() {
    var id = extractYoutubeVideoId();
    return id ? 'https://www.youtube.com/watch?v=' + id : null;
  }

  function getYoutubeDomTrack() {
    var titleElement = firstElement([
      '.title.ytmusic-player-bar',
      'ytmusic-player-bar .title',
      'h1.ytd-watch-metadata yt-formatted-string',
      '.ytp-title-link'
    ]);
    var title = titleElement
      ? cleanText(titleElement.getAttribute('title') || titleElement.textContent, 300)
      : '';
    if (!title) {
      var pageTitle = cleanText(document.title, 300).replace(/\s*-\s*YouTube( Music)?\s*$/i, '');
      if (!isGenericYoutubeTitle(pageTitle)) {
        title = pageTitle;
      }
    }
    var artist = '';
    var album = '';
    var byline = firstElement(['.byline.ytmusic-player-bar']);
    if (byline) {
      var links = [];
      try {
        links = byline.querySelectorAll('a');
      } catch (e) {}
      if (links.length > 0) {
        artist = cleanText(links[0].getAttribute('title') || links[0].textContent, 300);
      }
      if (links.length > 1) {
        album = cleanText(links[1].getAttribute('title') || links[1].textContent, 300);
      }
      if (!artist) {
        var parts = cleanText(byline.textContent).split(/\s*[•·]\s*/);
        if (parts.length > 0) {
          artist = cleanText(parts[0], 300);
        }
        if (parts.length > 1) {
          album = cleanText(parts[1], 300);
        }
      }
    }
    if (!artist) {
      var artistElement = firstElement([
        '.ytp-title-channel-name',
        'ytd-channel-name a',
        '#owner #channel-name a'
      ]);
      if (artistElement) {
        artist = cleanText(artistElement.getAttribute('title') || artistElement.textContent, 300);
      }
    }
    var artwork = firstImageFromSelectors([
      '.ytmusic-player-bar .image img',
      '.ytmusic-player-bar img',
      'ytmusic-player-bar img',
      '.ytp-cued-thumbnail-overlay-image',
      '.ytp-title-channel-logo'
    ]);
    if (!artwork) {
      artwork = normalizeHttpUrl(getMetaContent('og:image'));
    }
    return {
      title: title,
      artist: artist,
      album: album,
      artworkUrl: artwork,
      url: getYoutubeTrackUrl()
    };
  }

  function getYandexCoverUrl(raw) {
    if (!raw) {
      return null;
    }
    var value = raw;
    if (typeof value === 'object') {
      value = value.uri || value.url || value.src || value.coverUri || '';
    }
    var text = cleanText(value, 2048);
    if (!text) {
      return null;
    }
    if (text.indexOf('//') === 0) {
      text = 'https:' + text;
    }
    if (text.indexOf('%%') !== -1) {
      text = text.replace(/%%/g, '400x400');
    }
    if (text.indexOf('http://') !== 0 && text.indexOf('https://') !== 0) {
      text = 'https://' + text.replace(/^\/+/, '');
    }
    return normalizeHttpUrl(text);
  }

  function getYandexExternalTrack() {
    try {
      var target = typeof unsafeWindow !== 'undefined' && unsafeWindow ? unsafeWindow : window;
      var api = target ? target.externalAPI : null;
      if (!api) {
        return null;
      }
      var track = null;
      if (typeof api.getCurrentTrack === 'function') {
        track = api.getCurrentTrack();
      } else if (typeof api.getCurrentTrackInfo === 'function') {
        track = api.getCurrentTrackInfo();
      }
      if (!track || typeof track !== 'object') {
        return null;
      }
      var title = cleanText(track.title || track.name, 300);
      if (!title) {
        return null;
      }
      var artist = '';
      var artists = track.artists || track.artist;
      if (typeof artists === 'string') {
        artist = cleanText(artists, 300);
      } else if (artists && typeof artists.length === 'number') {
        var names = [];
        for (var i = 0; i < artists.length; i++) {
          var item = artists[i];
          if (!item) {
            continue;
          }
          var name = typeof item === 'string' ? item : (item.name || item.title || '');
          name = cleanText(name, 200);
          if (name) {
            names.push(name);
          }
        }
        artist = names.join(', ');
      } else if (artists && typeof artists === 'object') {
        artist = cleanText(artists.name || artists.title, 300);
      }
      if (!artist) {
        artist = cleanText(track.artistName || track.artist_name, 300);
      }
      var album = '';
      var rawAlbum = track.album || track.albumTitle;
      if (rawAlbum) {
        album = typeof rawAlbum === 'string'
          ? cleanText(rawAlbum, 300)
          : cleanText(rawAlbum.title || rawAlbum.name, 300);
      }
      if (!album && track.albums && typeof track.albums.length === 'number' && track.albums.length > 0) {
        var firstAlbum = track.albums[0];
        album = cleanText(firstAlbum && (firstAlbum.title || firstAlbum.name), 300);
      }
      var cover = track.coverUri || track.cover || track.artworkUrl || track.artwork || track.image;
      if (!cover && track.albums && typeof track.albums.length === 'number' && track.albums.length > 0) {
        var coverAlbum = track.albums[0];
        cover = coverAlbum && (coverAlbum.coverUri || coverAlbum.cover);
      }
      var artworkUrl = getYandexCoverUrl(cover);
      var duration = null;
      var durationMs = Number(track.durationMs);
      if (isFinite(durationMs) && durationMs > 0) {
        duration = durationMs / 1000;
      } else {
        var durationValue = Number(track.duration);
        if (isFinite(durationValue) && durationValue > 0) {
          duration = durationValue;
        }
      }
      var url = normalizeHttpUrl(track.url || track.link);
      var trackId = track.id || track.trackId;
      var albumId = track.albumId || (
        track.albums && typeof track.albums.length === 'number' && track.albums.length > 0
          ? track.albums[0] && track.albums[0].id
          : null
      );
      if (!url && trackId && albumId) {
        url = normalizeHttpUrl(
          'https://' + String(location.host || 'music.yandex.ru') +
          '/album/' + encodeURIComponent(String(albumId)) +
          '/track/' + encodeURIComponent(String(trackId))
        );
      }
      return {
        title: title,
        artist: artist,
        album: album,
        artworkUrl: artworkUrl,
        url: url,
        duration: duration
      };
    } catch (e) {
      return null;
    }
  }

  function getYandexDomTrack() {
    var titleElement = firstElement([
      '[data-test-id="PLAYER_TRACK_NAME"]',
      '[data-test-id="TRACK_NAME"]',
      '[class*="PlayerBar"] [class*="TrackName"]',
      '[class*="PlayerBar"] a[href*="/track/"]',
      '[class*="player-bar"] a[href*="/track/"]',
      '[class*="Player"] a[href*="/track/"]',
      '.d-track__name a',
      '.track__name a'
    ]);
    if (!titleElement) {
      return null;
    }
    var title = cleanText(
      titleElement.getAttribute('title') || titleElement.textContent,
      300
    );
    if (isYandexPageTitle(title)) {
      return null;
    }
    var url = null;
    if (titleElement.href) {
      url = normalizeHttpUrl(titleElement.href);
    }
    if (!url && titleElement.getAttribute) {
      var href = titleElement.getAttribute('href');
      if (href) {
        url = normalizeHttpUrl(href, location.href);
      }
    }
    var artist = '';
    var artistElement = firstElement([
      '[data-test-id="PLAYER_TRACK_ARTIST"]',
      '[class*="PlayerBar"] a[href*="/artist/"]',
      '[class*="player-bar"] a[href*="/artist/"]',
      '[class*="Player"] a[href*="/artist/"]',
      '.d-track__artists a',
      '.track__artists a'
    ]);
    if (artistElement) {
      artist = cleanText(
        artistElement.getAttribute('title') || artistElement.textContent,
        300
      );
    }
    var album = '';
    var albumElement = firstElement([
      '[data-test-id="PLAYER_TRACK_ALBUM"]',
      '[class*="PlayerBar"] a[href*="/album/"]',
      '[class*="player-bar"] a[href*="/album/"]',
      '[class*="Player"] a[href*="/album/"]',
      '.d-track__album a'
    ]);
    if (albumElement) {
      album = cleanText(
        albumElement.getAttribute('title') || albumElement.textContent,
        300
      );
    }
    var artwork = firstImageFromSelectors([
      '[class*="PlayerBar"] [class*="Cover"] img',
      '[class*="PlayerBar"] img',
      '[class*="player-bar"] img',
      '[class*="Player"] [class*="Cover"] img',
      '.player-controls__art img',
      '.d-track__cover img'
    ]);
    if (!artwork) {
      artwork = normalizeHttpUrl(getMetaContent('og:image'));
    }
    return {
      title: title,
      artist: artist,
      album: album,
      artworkUrl: artwork,
      url: url
    };
  }

  function getYandexLocationTrackUrl() {
    try {
      var path = String(location.pathname || '');
      if (/^\/album\/[^/]+\/track\/[^/]+\/?$/.test(path) || /^\/track\/[^/]+\/?$/.test(path)) {
        return normalizeHttpUrl(location.href);
      }
    } catch (e) {}
    return null;
  }

  function getYandexTrack(mediaMetadata) {
    var mediaCandidate = null;
    if (mediaMetadata && !isYandexPageTitle(mediaMetadata.title)) {
      mediaCandidate = {
        title: mediaMetadata.title,
        artist: mediaMetadata.artist,
        album: mediaMetadata.album,
        artworkUrl: mediaMetadata.artworkUrl,
        url: null,
        duration: null
      };
    }
    var external = getYandexExternalTrack();
    if (external && isYandexPageTitle(external.title)) {
      external = null;
    }
    var dom = getYandexDomTrack();
    var chosen = mediaCandidate || external || dom;
    if (!chosen) {
      return null;
    }
    var artist = chosen.artist || '';
    var album = chosen.album || '';
    var artwork = chosen.artworkUrl || null;
    var url = chosen.url || null;
    var duration = chosen.duration || null;
    var others = [mediaCandidate, external, dom];
    for (var i = 0; i < others.length; i++) {
      var other = others[i];
      if (!other || other === chosen) {
        continue;
      }
      if (!sameTrackTitle(chosen.title, other.title)) {
        continue;
      }
      if (!artist && other.artist) {
        artist = other.artist;
      }
      if (!album && other.album) {
        album = other.album;
      }
      if (!artwork && other.artworkUrl) {
        artwork = other.artworkUrl;
      }
      if (!url && other.url) {
        url = other.url;
      }
      if (!duration && other.duration) {
        duration = other.duration;
      }
    }
    if (!url) {
      url = getYandexLocationTrackUrl();
    }
    return {
      title: chosen.title,
      artist: artist,
      album: album,
      artworkUrl: artwork,
      url: url,
      duration: duration
    };
  }

  function getSoundCloudLocationTrackUrl() {
    try {
      var path = String(location.pathname || '');
      if (
        /^\/[A-Za-z0-9_-]+\/[A-Za-z0-9_-]+\/?$/.test(path) &&
        !/^\/(?:stream|you|discover|search|upload|settings|notifications|messages|charts|people|tags)(?:\/|$)/i.test(path)
      ) {
        return normalizeHttpUrl(location.href);
      }
    } catch (e) {}
    return null;
  }

  function getSoundCloudDomTrack() {
    var titleLink = firstElement(['.playbackSoundBadge__titleLink']);
    var title = titleLink
      ? cleanText(titleLink.getAttribute('title') || titleLink.textContent, 300)
      : '';
    var artistLink = firstElement(['.playbackSoundBadge__lightLink']);
    var artist = artistLink
      ? cleanText(artistLink.getAttribute('title') || artistLink.textContent, 300)
      : '';
    var url = null;
    if (titleLink) {
      if (titleLink.href) {
        url = normalizeHttpUrl(titleLink.href);
      }
      if (!url && titleLink.getAttribute) {
        url = normalizeHttpUrl(titleLink.getAttribute('href'), location.href);
      }
    }
    if (!url) {
      var locationUrl = getSoundCloudLocationTrackUrl();
      if (locationUrl) {
        url = locationUrl;
      }
    }
    var artwork = firstImageFromSelectors([
      '.playbackSoundBadge__avatar .image__full',
      '.playbackSoundBadge__avatar .image',
      '.playbackSoundBadge .image__full',
      '.playbackSoundBadge .image',
      '.playbackSoundBadge span.image',
      '.playbackSoundBadge__avatar',
      '.playbackSoundBadge__artwork'
    ]);
    if (!artwork) {
      artwork = normalizeHttpUrl(getMetaContent('og:image'));
    }
    var passedElement = firstElement(['.playbackTimeline__timePassed']);
    var durationElement = firstElement(['.playbackTimeline__duration']);
    return {
      title: title,
      artist: artist,
      album: '',
      artworkUrl: artwork,
      url: url,
      domPosition: passedElement ? parseTimeText(passedElement.textContent) : null,
      domDuration: durationElement ? parseTimeText(durationElement.textContent) : null
    };
  }

  function getCurrentTrackSnapshot() {
    var activeMedia = findPlayingMedia();
    if (!isSitePlaying(activeMedia)) {
      return null;
    }
    var media = getMediaPositionAndDuration(activeMedia);
    var mediaMetadata = getMediaSessionMetadata();
    var result = null;
    if (playbackSite === 'youtube') {
      var youtubeDom = getYoutubeDomTrack();
      var youtubeTitle = cleanText(
        (mediaMetadata && mediaMetadata.title) || youtubeDom.title,
        300
      );
      if (isGenericYoutubeTitle(youtubeTitle)) {
        return null;
      }
      var youtubeArtist = (mediaMetadata && mediaMetadata.artist) || '';
      var youtubeAlbum = (mediaMetadata && mediaMetadata.album) || '';
      var youtubeArtwork = mediaMetadata && mediaMetadata.artworkUrl ? mediaMetadata.artworkUrl : null;
      if (youtubeDom.title && sameTrackTitle(youtubeTitle, youtubeDom.title)) {
        if (!youtubeArtist) {
          youtubeArtist = youtubeDom.artist;
        }
        if (!youtubeAlbum) {
          youtubeAlbum = youtubeDom.album;
        }
        if (!youtubeArtwork) {
          youtubeArtwork = youtubeDom.artworkUrl;
        }
      }
      if (!youtubeArtwork) {
        youtubeArtwork = youtubeDom.artworkUrl;
      }
      result = {
        source: 'youtube',
        title: youtubeTitle,
        artist: youtubeArtist,
        album: youtubeAlbum,
        artworkUrl: youtubeArtwork,
        url: getYoutubeTrackUrl(),
        durationSeconds: media.duration,
        positionSeconds: media.position
      };
    } else if (playbackSite === 'yandex-music') {
      var yandexTrack = getYandexTrack(mediaMetadata);
      if (!yandexTrack) {
        return null;
      }
      result = {
        source: 'yandex-music',
        title: yandexTrack.title,
        artist: yandexTrack.artist,
        album: yandexTrack.album,
        artworkUrl: yandexTrack.artworkUrl,
        url: yandexTrack.url,
        durationSeconds: media.duration || yandexTrack.duration,
        positionSeconds: media.position
      };
    } else if (playbackSite === 'soundcloud') {
      var soundCloudDom = getSoundCloudDomTrack();
      var soundCloudTitle = cleanText(
        (mediaMetadata && mediaMetadata.title) || soundCloudDom.title,
        300
      );
      if (isGenericSoundCloudTitle(soundCloudTitle)) {
        return null;
      }
      var soundCloudArtist = mediaMetadata && mediaMetadata.artist
        ? mediaMetadata.artist
        : soundCloudDom.artist;
      var soundCloudAlbum = mediaMetadata && mediaMetadata.album ? mediaMetadata.album : '';
      var soundCloudArtwork =
        (mediaMetadata && mediaMetadata.artworkUrl) || soundCloudDom.artworkUrl || null;
      var soundCloudUrl = soundCloudDom.url || getSoundCloudLocationTrackUrl();
      var soundCloudDuration = media.duration || soundCloudDom.domDuration;
      var soundCloudPosition = activeMedia ? media.position : soundCloudDom.domPosition;
      if (soundCloudPosition === null || soundCloudPosition === undefined) {
        soundCloudPosition = 0;
      }
      result = {
        source: 'soundcloud',
        title: soundCloudTitle,
        artist: soundCloudArtist,
        album: soundCloudAlbum,
        artworkUrl: soundCloudArtwork,
        url: soundCloudUrl,
        durationSeconds: soundCloudDuration,
        positionSeconds: soundCloudPosition
      };
    }
    if (!result) {
      return null;
    }
    result.title = cleanText(result.title, 300);
    if (!result.title) {
      return null;
    }
    result.artist = cleanText(result.artist, 300) || null;
    result.album = cleanText(result.album, 300) || null;
    result.artworkUrl = normalizeHttpUrl(result.artworkUrl) || null;
    result.url = normalizeHttpUrl(result.url) || null;
    result.durationSeconds = normalizeDuration(result.durationSeconds);
    result.positionSeconds = normalizePosition(result.positionSeconds);
    return result;
  }

  function buildTrackKey(snapshot) {
    return [
      snapshot.source || '',
      snapshot.url || '',
      snapshot.title || '',
      snapshot.artist || '',
      snapshot.album || ''
    ].join('|');
  }

  function readWinner() {
    try {
      if (typeof GM_getValue !== 'function') {
        return null;
      }
      var raw = GM_getValue(winnerStorageKey, '');
      if (!raw) {
        return null;
      }
      var value = raw;
      if (typeof raw === 'string') {
        value = JSON.parse(raw);
      }
      if (!value || typeof value !== 'object' || value.tabId === undefined || value.tabId === null) {
        return null;
      }
      return {
        tabId: String(value.tabId),
        startedAt: typeof value.startedAt === 'number' && isFinite(value.startedAt) ? value.startedAt : 0,
        source: value.source ? String(value.source) : '',
        playing: value.playing === true,
        updatedAt: typeof value.updatedAt === 'number' && isFinite(value.updatedAt) ? value.updatedAt : 0
      };
    } catch (e) {
      return null;
    }
  }

  function writeWinner(record) {
    try {
      if (typeof GM_setValue !== 'function') {
        return;
      }
      GM_setValue(winnerStorageKey, record ? JSON.stringify(record) : '');
    } catch (e) {}
  }

  function isWinnerStale(record, now) {
    return !!(record && record.playing && record.updatedAt > 0 && now - record.updatedAt > winnerStaleMs);
  }

  function postTrackReport(payload) {
    try {
      if (typeof GM_xmlhttpRequest !== 'function') {
        return;
      }
      GM_xmlhttpRequest({
        method: 'POST',
        url: baseUrl + trackEndpoint,
        headers: { 'Content-Type': 'application/json' },
        data: JSON.stringify(payload),
        timeout: reportTimeoutMs,
        onload: function () {},
        onerror: function () {},
        ontimeout: function () {},
        onabort: function () {}
      });
    } catch (e) {}
  }

  function buildPlayingPayload(snapshot) {
    return {
      source: snapshot.source,
      title: snapshot.title,
      artist: snapshot.artist,
      album: snapshot.album,
      artworkUrl: snapshot.artworkUrl,
      url: snapshot.url,
      durationSeconds: snapshot.durationSeconds,
      positionSeconds: normalizePosition(snapshot.positionSeconds),
      playing: true,
      tabId: tabId,
      startedAt: startedAt
    };
  }

  function sendPlayingReport(snapshot, now) {
    postTrackReport(buildPlayingPayload(snapshot));
    lastSentPlaying = true;
    lastSentKey = currentTrackKey;
    lastSentStartedAt = startedAt;
    lastReportAt = now;
    lastMetadata = snapshot;
    lastPosition = snapshot.positionSeconds;
  }

  function sendClearReport() {
    if (!lastSentPlaying) {
      return;
    }
    var metadata = lastMetadata || {};
    postTrackReport({
      source: metadata.source || playbackSite,
      title: metadata.title || '',
      artist: metadata.artist || null,
      album: metadata.album || null,
      artworkUrl: metadata.artworkUrl || null,
      url: metadata.url || null,
      durationSeconds: metadata.durationSeconds || null,
      positionSeconds: 0,
      playing: false,
      tabId: tabId,
      startedAt: startedAt
    });
    lastSentPlaying = false;
    lastSentKey = '';
    lastSentStartedAt = 0;
    lastReportAt = Date.now();
  }

  function writeWinnerState(now) {
    writeWinner({
      tabId: tabId,
      startedAt: startedAt,
      source: lastMetadata ? lastMetadata.source : playbackSite,
      playing: true,
      updatedAt: now
    });
  }

  function otherWinnerIsNewer(shared, now) {
    return !!(
      shared &&
      shared.playing &&
      shared.tabId !== tabId &&
      !isWinnerStale(shared, now) &&
      shared.startedAt >= startedAt
    );
  }

  function handleStopped() {
    var shared = readWinner();
    var otherNewer = otherWinnerIsNewer(shared, Date.now());
    if (lastSentPlaying && !otherNewer) {
      sendClearReport();
    }
    if (!otherNewer && shared && shared.tabId === tabId && shared.startedAt === startedAt) {
      writeWinner(null);
    }
    activePlaying = false;
    isWinner = false;
    currentTrackKey = '';
    startedAt = 0;
    lastMetadata = null;
    lastPosition = 0;
    lastSentPlaying = false;
    lastSentKey = '';
    lastSentStartedAt = 0;
  }

  function handlePageHide() {
    if (!activePlaying && !lastSentPlaying) {
      return;
    }
    var shared = readWinner();
    var otherNewer = otherWinnerIsNewer(shared, Date.now());
    if (lastSentPlaying && !otherNewer) {
      sendClearReport();
    }
    if (!otherNewer && shared && shared.tabId === tabId && shared.startedAt === startedAt) {
      writeWinner(null);
    }
    activePlaying = false;
    isWinner = false;
  }

  function syncState(forceReason) {
    var now = Date.now();
    var snapshot = getCurrentTrackSnapshot();
    if (!snapshot) {
      if (activePlaying || isWinner || lastSentPlaying) {
        handleStopped();
      }
      return;
    }
    var snapshotKey = buildTrackKey(snapshot);
    var newPlayback = false;
    var trackChanged = false;
    if (!activePlaying) {
      activePlaying = true;
      startedAt = now;
      currentTrackKey = snapshotKey;
      newPlayback = true;
    } else if (snapshotKey !== currentTrackKey) {
      startedAt = now;
      currentTrackKey = snapshotKey;
      trackChanged = true;
    }
    lastMetadata = snapshot;
    lastPosition = snapshot.positionSeconds;
    var shared = readWinner();
    if (otherWinnerIsNewer(shared, now)) {
      if (isWinner) {
        isWinner = false;
      }
      lastSentPlaying = false;
      lastSentKey = '';
      lastSentStartedAt = 0;
      return;
    }
    isWinner = true;
    var sharedMatches = !!(
      shared &&
      shared.playing === true &&
      shared.tabId === tabId &&
      shared.startedAt === startedAt &&
      shared.source === snapshot.source
    );
    if (!sharedMatches || !shared.updatedAt || now - shared.updatedAt >= 5000) {
      writeWinnerState(now);
    }
    var reportNeeded = !!(
      forceReason ||
      newPlayback ||
      trackChanged ||
      !lastSentPlaying ||
      lastSentKey !== snapshotKey ||
      lastSentStartedAt !== startedAt ||
      now - lastReportAt >= keepaliveMs
    );
    if (reportNeeded) {
      writeWinnerState(now);
      sendPlayingReport(snapshot, now);
    }
  }

  function onMediaEvent(reason) {
    try {
      syncState(reason);
    } catch (e) {}
  }

  try {
    document.addEventListener('play', function () {
      onMediaEvent('play');
    }, true);
    document.addEventListener('pause', function () {
      onMediaEvent('pause');
    }, true);
    document.addEventListener('ended', function () {
      onMediaEvent('ended');
    }, true);
    document.addEventListener('seeked', function () {
      onMediaEvent('seeked');
    }, true);
    document.addEventListener('loadedmetadata', function () {
      onMediaEvent('loadedmetadata');
    }, true);
  } catch (e) {}
  try {
    window.addEventListener('pagehide', handlePageHide);
    window.addEventListener('beforeunload', handlePageHide);
  } catch (e) {}
  try {
    setInterval(function () {
      try {
        syncState('');
      } catch (e) {}
    }, reconcileMs);
  } catch (e) {}
  try {
    setInterval(function () {
      try {
        syncState('keepalive');
      } catch (e) {}
    }, keepaliveMs);
  } catch (e) {}
  try {
    syncState('startup');
  } catch (e) {}
})();

__marsCookieSyncStart = function () {
  'use strict';
  var roots = providerRoots && providerRoots[provider] ? providerRoots[provider] : [];
  var lastHashKey = 'mars_cookies_last_hash_' + provider;
  var inFlight = false;

  function sanitizeText(value, maxLength) {
    return String(value === undefined || value === null ? '' : value)
      .replace(/[\u0000-\u001f\u007f]+/g, ' ')
      .trim()
      .slice(0, maxLength);
  }

  function report(level, action, message) {
    try {
      if (typeof reportClientLog === 'function') {
        reportClientLog(level, action, sanitizeText(message, 1000));
      }
    } catch (e) {}
  }

  function notifyUser(text) {
    try {
      if (typeof GM_notification === 'function') {
        GM_notification({
          title: 'MARS Cookies',
          text: sanitizeText(text, 500),
          timeout: 6000
        });
      }
    } catch (e) {}
  }

  function listCookies(details) {
    return new Promise(function (resolve, reject) {
      try {
        if (typeof GM_cookie === 'undefined' || !GM_cookie || typeof GM_cookie.list !== 'function') {
          reject(new Error('GM_cookie unavailable'));
          return;
        }
        GM_cookie.list(details, function (cookies, error) {
          if (error) {
            reject(new Error(String(error)));
          } else {
            resolve(Array.isArray(cookies) ? cookies : []);
          }
        });
      } catch (e) {
        reject(e);
      }
    });
  }

  function readAllowedCookies() {
    if (!roots.length) {
      return Promise.resolve({ cookies: [], errors: [] });
    }
    var cookies = [];
    var errors = [];
    var chain = Promise.resolve();
    roots.forEach(function (root) {
      chain = chain.then(function () {
        return listCookies({ domain: root }).then(function (items) {
          items.forEach(function (item) {
            cookies.push(item);
          });
        }).catch(function (error) {
          errors.push(String(error));
        });
      });
    });
    return chain.then(function () {
      return { cookies: cookies, errors: errors };
    });
  }

  function isAllowedDomain(domain) {
    var host = String(domain || '').toLowerCase().replace(/^\.+/, '');
    return roots.some(function (root) {
      return host === root || host.slice(-(root.length + 1)) === '.' + root;
    });
  }

  function isValidName(value) {
    return typeof value === 'string' && value.length > 0 && !/[\s\u0000-\u001f\u007f]/.test(value);
  }

  function buildNetscape(cookies) {
    var byKey = Object.create(null);
    var order = [];
    cookies.forEach(function (cookie) {
      if (!cookie) return;
      var name = cookie.name === undefined || cookie.name === null ? '' : String(cookie.name);
      var value = cookie.value === undefined || cookie.value === null ? '' : String(cookie.value);
      if (!isValidName(name) || /[\u0000-\u001f\u007f]/.test(value)) return;
      var rawDomain = cookie.domain ? String(cookie.domain).toLowerCase() : '';
      if (!rawDomain || !isAllowedDomain(rawDomain)) return;
      var hostOnly = cookie.hostOnly === true;
      var domain = rawDomain.replace(/^\.+/, '');
      if (!hostOnly) domain = '.' + domain;
      var path = cookie.path ? String(cookie.path) : '/';
      if (path.length === 0 || path.charAt(0) !== '/' || /[\u0000-\u001f\u007f]/.test(path)) return;
      var secure = cookie.secure === true;
      var httpOnly = cookie.httpOnly === true;
      var expiration = 0;
      if (!cookie.session && typeof cookie.expirationDate === 'number' && isFinite(cookie.expirationDate)) {
        expiration = Math.max(0, Math.floor(cookie.expirationDate));
      }
      var dedupeKey = (domain.charAt(0) === '.' ? domain.slice(1) : domain) + '\n' + path + '\n' + name;
      if (!byKey[dedupeKey]) order.push(dedupeKey);
      byKey[dedupeKey] = {
        name: name,
        value: value,
        domain: domain,
        hostOnly: hostOnly,
        path: path,
        secure: secure,
        httpOnly: httpOnly,
        expiration: expiration
      };
    });
    if (!order.length) return '';
    var lines = ['# Netscape HTTP Cookie File'];
    order.forEach(function (key) {
      var item = byKey[key];
      lines.push(
        (item.httpOnly ? '#HttpOnly_' : '')
          + item.domain + '\t'
          + (item.hostOnly ? 'FALSE' : 'TRUE') + '\t'
          + item.path + '\t'
          + (item.secure ? 'TRUE' : 'FALSE') + '\t'
          + item.expiration + '\t'
          + item.name + '\t'
          + item.value
      );
    });
    return lines.join('\n') + '\n';
  }

  function hashText(text) {
    var hash = 2166136261;
    for (var i = 0; i < text.length; i++) {
      hash ^= text.charCodeAt(i);
      hash = Math.imul(hash, 16777619);
    }
    return (hash >>> 0).toString(16);
  }

  function getStoredHash() {
    try {
      return GM_getValue(lastHashKey, '') || '';
    } catch (e) {
      return '';
    }
  }

  function setStoredHash(hash) {
    try {
      GM_setValue(lastHashKey, hash);
    } catch (e) {}
  }

  function postSync(jar) {
    return new Promise(function (resolve) {
      try {
        var headers = {
          'Content-Type': 'text/plain;charset=utf-8',
          'X-MARS-Loader-Version': String(loaderVersion || '')
        };
        if (scriptRevision !== null && scriptRevision !== undefined) {
          headers['X-MARS-Script-Revision'] = String(scriptRevision);
        }
        GM_xmlhttpRequest({
          method: 'POST',
          url: baseUrl + '/api/YouTube/cookies/' + encodeURIComponent(provider) + '/sync',
          headers: headers,
          data: jar,
          timeout: 120000,
          onload: function (response) {
            resolve({ status: response.status, body: response.responseText });
          },
          onerror: function () {
            resolve({ status: 0, body: '' });
          },
          ontimeout: function () {
            resolve({ status: 0, body: '' });
          }
        });
      } catch (e) {
        resolve({ status: 0, body: '' });
      }
    });
  }

  function parseResponse(response) {
    var parsed = null;
    try {
      parsed = JSON.parse(response.body || '{}');
    } catch (e) {}
    var result = parsed && parsed.result ? parsed.result : null;
    return {
      httpStatus: response.status,
      success: !!(parsed && parsed.success),
      outcome: result && typeof result.outcome === 'string' ? result.outcome : '',
      message: sanitizeText((result && result.message) || (parsed && parsed.errorMessage) || '', 500)
    };
  }

  function checkAndSync(force) {
    if (inFlight) return Promise.resolve();
    inFlight = true;
    var snapshotHash = '';
    return readAllowedCookies().then(function (readResult) {
      if (!readResult.cookies.length) {
        if (readResult.errors.length) {
          report('warning', 'cookie-list-failed', 'Не удалось прочитать cookies: ' + readResult.errors.join('; '));
        } else {
          report('info', 'no-cookies', 'Подходящих cookies для ' + provider + ' не найдено.');
        }
        return;
      }
      var jar = buildNetscape(readResult.cookies);
      if (!jar) {
        report('warning', 'invalid-cookies', 'Не удалось сериализовать cookies для ' + provider + '.');
        return;
      }
      snapshotHash = hashText(jar);
      if (!force && snapshotHash === getStoredHash()) {
        return;
      }
      return postSync(jar).then(function (response) {
        var parsed = parseResponse(response);
        if (parsed.httpStatus === 429) {
          report('warning', 'sync-rate-limited', 'Синхронизация cookies временно ограничена по частоте.');
          if (force) notifyUser('Синхронизация cookies ограничена по частоте. Попробуйте позже.');
          return;
        }
        if (parsed.httpStatus >= 200 && parsed.httpStatus < 300 && parsed.success) {
          setStoredHash(snapshotHash);
          report('info', 'sync-succeeded', 'Cookies синхронизированы.');
          if (force) notifyUser('Cookies MARS синхронизированы и проверены.');
          return;
        }
        if (parsed.httpStatus >= 200 && parsed.httpStatus < 300) {
          var outcome = String(parsed.outcome || 'failed').toLowerCase().replace(/[^a-z0-9-]+/g, '-').slice(0, 48);
          if (outcome === 'rejected' || outcome === 'verification-unavailable') {
            setStoredHash(snapshotHash);
          }
          var level = outcome === 'storage-unavailable' ? 'error' : 'warning';
          report(level, 'sync-' + outcome, parsed.message || ('Синхронизация завершилась: ' + outcome));
          if (force) notifyUser('MARS cookies: ' + (parsed.message || outcome));
          return;
        }
        report(response.status === 0 ? 'error' : 'warning', 'sync-failed', 'Сетевая ошибка или HTTP ' + response.status + ' при синхронизации cookies.');
        if (force) notifyUser('Не удалось синхронизировать cookies MARS (HTTP ' + response.status + ').');
      });
    }).catch(function (error) {
      report('error', 'sync-error', sanitizeText(error && error.message ? error.message : error, 500));
      if (force) notifyUser('Ошибка синхронизации cookies MARS.');
    }).then(function () {
      inFlight = false;
    }, function () {
      inFlight = false;
    });
  }

  function collectCapabilities() {
    var capabilities = [];
    try {
      if (typeof GM_cookie !== 'undefined' && GM_cookie && typeof GM_cookie.list === 'function') {
        capabilities.push('gm-cookie');
      }
    } catch (e) {}
    try {
      if (typeof GM_xmlhttpRequest === 'function') {
        capabilities.push('gm-xmlhttp-request');
      }
    } catch (e) {}
    try {
      if (typeof GM_getValue === 'function') {
        capabilities.push('gm-get-value');
      }
    } catch (e) {}
    try {
      if (typeof GM_setValue === 'function') {
        capabilities.push('gm-set-value');
      }
    } catch (e) {}
    try {
      if (typeof GM_notification === 'function') {
        capabilities.push('gm-notification');
      }
    } catch (e) {}
    try {
      if (typeof GM_registerMenuCommand === 'function') {
        capabilities.push('gm-register-menu-command');
      }
    } catch (e) {}
    try {
      if (typeof unsafeWindow !== 'undefined') {
        capabilities.push('unsafe-window');
      }
    } catch (e) {}
    return capabilities;
  }

  var heartbeatInFlight = false;
  var lastHeartbeatAt = 0;
  var heartbeatThrottleMs = 5000;
  var heartbeatIntervalMs = 15000;

  function postHeartbeat() {
    if (heartbeatInFlight) return;
    try {
      if (typeof GM_xmlhttpRequest !== 'function') return;
      heartbeatInFlight = true;
      var payload = {
        provider: provider,
        loaderVersion: loaderVersion,
        scriptRevision: scriptRevision,
        capabilities: collectCapabilities()
      };
      GM_xmlhttpRequest({
        method: 'POST',
        url: baseUrl + '/api/YouTube/cookies/userscript/heartbeat',
        headers: { 'Content-Type': 'application/json' },
        data: JSON.stringify(payload),
        timeout: 15000,
        onload: function (response) {
          heartbeatInFlight = false;
          try {
            if (response.status < 200 || response.status >= 300) return;
            var parsed = JSON.parse(response.responseText || '{}');
            if (parsed && parsed.success && parsed.result && parsed.result.syncRequested === true) {
              checkAndSync(true);
            }
          } catch (e) {}
        },
        onerror: function () {
          heartbeatInFlight = false;
        },
        ontimeout: function () {
          heartbeatInFlight = false;
        },
        onabort: function () {
          heartbeatInFlight = false;
        }
      });
    } catch (e) {
      heartbeatInFlight = false;
    }
  }

  function triggerHeartbeat() {
    var now = Date.now();
    if (now - lastHeartbeatAt < heartbeatThrottleMs) return;
    lastHeartbeatAt = now;
    postHeartbeat();
  }

  try {
    if (typeof GM_registerMenuCommand === 'function') {
      GM_registerMenuCommand('Синхронизировать cookies MARS', function () {
        checkAndSync(true);
      });
    }
  } catch (e) {}
  try {
    window.addEventListener('focus', function () {
      checkAndSync(false);
      triggerHeartbeat();
    });
  } catch (e) {}
  try {
    document.addEventListener('visibilitychange', function () {
      if (document.visibilityState === 'visible') {
        triggerHeartbeat();
      }
    });
  } catch (e) {}
  try {
    setInterval(function () {
      checkAndSync(false);
    }, 60000);
  } catch (e) {}
  try {
    setInterval(function () {
      triggerHeartbeat();
    }, heartbeatIntervalMs);
  } catch (e) {}
  checkAndSync(false);
  triggerHeartbeat();
};
if (__marsCookieSyncActive) {
  __marsCookieSyncStart();
}
""";
}
