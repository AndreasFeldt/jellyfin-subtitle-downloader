using System;
using System.IO;
using System.Linq;
using System.Net.Mime;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleDownloader.Configuration;
using Jellyfin.Plugin.SubtitleDownloader.Models;
using Jellyfin.Plugin.SubtitleDownloader.Services;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SubtitleDownloader.Controllers;

/// <summary>
/// API Controller for in-player subtitle search, downloads, and configuration management.
/// </summary>
[ApiController]
[Route("SubtitleDownloader")]
public class SubtitleDownloaderController : ControllerBase
{
    // Jellyfin's admin-only policy and the claim that carries the signed-in user's id
    private const string AdminPolicy = "RequiresElevation";
    private const string UserIdClaim = "Jellyfin-UserId";
    private const string SubtitleManagementPolicy = "SubtitleManagement";

    private readonly SubtitleAggregatorService _aggregatorService;
    private readonly SeasonDownloadService _seasonDownloads;
    private readonly ILibraryManager _libraryManager;
    private readonly IUserManager _userManager;
    private readonly IAuthorizationService _authorizationService;
    private readonly IConfigurationManager _configManager;
    private readonly ILogger<SubtitleDownloaderController> _logger;

    public SubtitleDownloaderController(
        SubtitleAggregatorService aggregatorService,
        SeasonDownloadService seasonDownloads,
        ILibraryManager libraryManager,
        IUserManager userManager,
        IAuthorizationService authorizationService,
        IConfigurationManager configManager,
        ILogger<SubtitleDownloaderController> logger)
    {
        _aggregatorService = aggregatorService;
        _seasonDownloads = seasonDownloads;
        _libraryManager = libraryManager;
        _userManager = userManager;
        _authorizationService = authorizationService;
        _configManager = configManager;
        _logger = logger;
    }

    /// <summary>
    /// Serves the client-side JavaScript for the in-player subtitle modal and controls.
    /// </summary>
    [HttpGet("ClientScript")]
    [Produces("application/javascript")]
    public ActionResult GetClientScript()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("Jellyfin.Plugin.SubtitleDownloader.Web.SubtitleDownloader.js");
        if (stream == null)
        {
            return NotFound("Client script resource not found.");
        }

        using var reader = new StreamReader(stream);
        string content = reader.ReadToEnd();
        // Always revalidate so a plugin update reaches the browser without a hard refresh
        Response.Headers.CacheControl = "no-cache";
        return Content(content, "application/javascript; charset=utf-8");
    }

    /// <summary>
    /// Serves the CSS styling for the in-player subtitle modal.
    /// </summary>
    [HttpGet("ClientStyle")]
    [Produces("text/css")]
    public ActionResult GetClientStyle()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream("Jellyfin.Plugin.SubtitleDownloader.Web.SubtitleDownloader.css");
        if (stream == null)
        {
            return NotFound("Client style resource not found.");
        }

        using var reader = new StreamReader(stream);
        string content = reader.ReadToEnd();
        // Always revalidate so a plugin update reaches the browser without a hard refresh
        Response.Headers.CacheControl = "no-cache";
        return Content(content, "text/css; charset=utf-8");
    }

    /// <summary>
    /// Gets the current plugin configuration.
    /// </summary>
    [HttpGet("Configuration")]
    [Authorize(Policy = AdminPolicy)]
    public ActionResult<PluginConfiguration> GetConfiguration()
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        return Ok(config);
    }

    /// <summary>
    /// Updates the plugin configuration.
    /// </summary>
    [HttpPost("Configuration")]
    [Authorize(Policy = AdminPolicy)]
    public ActionResult UpdateConfiguration([FromBody] PluginConfiguration newConfig)
    {
        if (newConfig == null)
        {
            return BadRequest("Configuration cannot be null.");
        }

        Plugin.Instance?.UpdateConfiguration(newConfig);
        return Ok(new { success = true, message = "Configuration saved successfully." });
    }

    /// <summary>
    /// Tests connectivity for one or all providers.
    /// </summary>
    [HttpPost("TestProvider")]
    [Authorize(Policy = AdminPolicy)]
    public async Task<ActionResult> TestProvider([FromQuery] string? provider, CancellationToken cancellationToken)
    {
        var results = await _aggregatorService.TestProvidersAsync(provider, cancellationToken).ConfigureAwait(false);
        return Ok(results);
    }

    /// <summary>
    /// Lists the subtitle languages the player can search for, and what the signed-in user may do.
    /// </summary>
    [HttpGet("Languages")]
    [Authorize]
    public async Task<ActionResult> GetLanguages()
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var defaults = LanguageCodes.ParseList(config.PreferredLanguages)
            .Where(c => LanguageCodes.Find(c) != null)
            .ToList();
        bool permitted = await HasSubtitlePermissionAsync().ConfigureAwait(false);

        return Ok(new
        {
            languages = LanguageCodes.All.Select(l => new { code = l.Code, threeLetter = l.ThreeLetter, name = l.Name }),
            defaults,
            defaultFilters = new { noSdh = config.HideSdhByDefault, noForced = config.HideForcedByDefault },
            canSearch = permitted || !config.RequirePermissionToSearch,
            canDownload = permitted || !config.RequireSubtitleManagementPermission,
            canDelete = permitted
        });
    }

    /// <summary>
    /// True for administrators and users with Jellyfin's "Allow subtitle management" permission.
    /// </summary>
    private async Task<bool> HasSubtitlePermissionAsync()
    {
        // Administrators always may; Jellyfin's own permission check does not include them automatically
        var admin = await _authorizationService.AuthorizeAsync(User, AdminPolicy).ConfigureAwait(false);
        if (admin.Succeeded)
        {
            return true;
        }

        var result = await _authorizationService.AuthorizeAsync(User, SubtitleManagementPolicy).ConfigureAwait(false);
        return result.Succeeded;
    }

    /// <summary>
    /// True unless the admin requires Jellyfin's subtitle management permission and the user lacks it.
    /// </summary>
    private async Task<bool> CanDownloadAsync()
        => Plugin.Instance?.Configuration.RequireSubtitleManagementPermission == false
            || await HasSubtitlePermissionAsync().ConfigureAwait(false);

    private async Task<bool> CanSearchAsync()
        => Plugin.Instance?.Configuration.RequirePermissionToSearch != true
            || await HasSubtitlePermissionAsync().ConfigureAwait(false);

    /// <summary>
    /// True if the signed-in user may see the item (library access, parental rating).
    /// </summary>
    private bool TryGetUserId(out Guid userId)
        => Guid.TryParse(User.FindFirst(UserIdClaim)?.Value, out userId);

    private bool CanAccess(BaseItem item)
    {
        if (!TryGetUserId(out var userId))
        {
            return false;
        }

        var user = _userManager.GetUserById(userId);
        return user != null && item.IsVisibleStandalone(user);
    }

    /// <summary>
    /// Turns the "language" query parameter ("sv,en", "swe", "all") into the normalized list providers expect.
    /// </summary>
    private static string NormalizeLanguageParameter(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return "en";
        }

        var codes = LanguageCodes.ParseList(language);
        return codes.Count == 0 ? "all" : string.Join(',', codes);
    }

    /// <summary>
    /// Searches for subtitles across all configured providers.
    /// </summary>
    [HttpGet("Search")]
    [Authorize]
    public async Task<ActionResult> Search(
        [FromQuery] Guid itemId,
        [FromQuery] string? query,
        [FromQuery] string? language,
        [FromQuery] int? season,
        [FromQuery] int? episode,
        [FromQuery] int? year,
        CancellationToken cancellationToken)
    {
        var item = _libraryManager.GetItemById(itemId) as Video;
        if (item == null || !CanAccess(item))
        {
            return NotFound($"Item with ID {itemId} not found.");
        }

        if (!await CanSearchAsync().ConfigureAwait(false))
        {
            return StatusCode(StatusCodes.Status403Forbidden, "You don't have permission to search for subtitles.");
        }

        var searchQuery = SearchQueryBuilder.Build(item, query, NormalizeLanguageParameter(language), season, episode, year);
        string? seriesName = searchQuery.SeriesName;
        int? seasonNumber = searchQuery.SeasonNumber;
        int? episodeNumber = searchQuery.EpisodeNumber;
        string? releaseName = searchQuery.ReleaseName;
        string? movieHash = searchQuery.MovieHash;

        var results = await _aggregatorService.SearchAllAsync(searchQuery, cancellationToken).ConfigureAwait(false);

        return Ok(new
        {
            item = new
            {
                id = item.Id,
                name = item.Name,
                seriesName,
                seasonNumber,
                episodeNumber,
                year = item.ProductionYear,
                releaseName,
                movieHash,
                hasHash = !string.IsNullOrEmpty(movieHash)
            },
            results,
            errors = searchQuery.Errors.Distinct().OrderBy(e => e, StringComparer.Ordinal).ToList()
        });
    }

    /// <summary>
    /// Downloads, converts to UTF-8/WebVTT, saves beside media file, and returns VTT content for instant player display.
    /// </summary>
    [HttpPost("Download")]
    [Authorize]
    public async Task<ActionResult> Download(
        [FromBody] DownloadSubtitleRequest request,
        CancellationToken cancellationToken)
    {
        if (request == null || string.IsNullOrEmpty(request.SubtitleId))
        {
            return BadRequest("Invalid download request.");
        }

        var item = _libraryManager.GetItemById(request.ItemId) as Video;
        if (item == null || !CanAccess(item))
        {
            return NotFound($"Item with ID {request.ItemId} not found.");
        }

        if (!await CanDownloadAsync().ConfigureAwait(false))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new DownloadSubtitleResponse
            {
                Success = false,
                Message = "You don't have permission to download subtitles. Ask an administrator to enable \"Allow subtitle management\" for your user."
            });
        }

        try
        {
            var response = await _aggregatorService.DownloadAndApplyAsync(request, cancellationToken).ConfigureAwait(false);
            // The browser needs the stream index and file name, not where the library lives on the server's disk
            response.FilePath = null;
            if (!response.Success)
            {
                return BadRequest(response);
            }

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to download subtitle {Id}", request.SubtitleId);
            return StatusCode(500, new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// Lists the subtitles this plugin has saved beside a video.
    /// </summary>
    [HttpGet("Downloaded")]
    [Authorize]
    public ActionResult GetDownloaded([FromQuery] Guid itemId)
    {
        var item = _libraryManager.GetItemById(itemId) as Video;
        if (item == null || !CanAccess(item))
        {
            return NotFound($"Item with ID {itemId} not found.");
        }

        return Ok(_aggregatorService.ListDownloaded(item));
    }

    /// <summary>
    /// Deletes a subtitle this plugin saved beside a video. Always needs the subtitle management
    /// permission (or an administrator), whatever the download setting says.
    /// </summary>
    [HttpDelete("Downloaded")]
    [Authorize]
    public async Task<ActionResult> DeleteDownloaded([FromQuery] Guid itemId, [FromQuery] string? fileName)
    {
        var item = _libraryManager.GetItemById(itemId) as Video;
        if (item == null || !CanAccess(item))
        {
            return NotFound($"Item with ID {itemId} not found.");
        }

        if (!await HasSubtitlePermissionAsync().ConfigureAwait(false))
        {
            return StatusCode(StatusCodes.Status403Forbidden, "You don't have permission to delete subtitles.");
        }

        try
        {
            return _aggregatorService.DeleteDownloaded(item, fileName) ? NoContent() : NotFound("That subtitle was not downloaded by this plugin.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete subtitle {FileName} of {ItemId}", fileName, itemId);
            return StatusCode(500, "The subtitle file could not be deleted.");
        }
    }

    /// <summary>
    /// Starts downloading subtitles for every episode of a season (given a season, or any episode of it).
    /// </summary>
    [HttpPost("SeasonDownload")]
    [Authorize]
    public async Task<ActionResult<SeasonJobStatus>> StartSeasonDownload([FromBody] SeasonDownloadRequest request)
    {
        if (request == null || !TryGetUserId(out var userId))
        {
            return BadRequest("Invalid request.");
        }

        var item = _libraryManager.GetItemById(request.ItemId);
        if (item == null || !CanAccess(item))
        {
            return NotFound($"Item with ID {request.ItemId} not found.");
        }

        (Guid SeriesId, int? Season, string? SeriesName) target;
        switch (item)
        {
            case Episode episode:
                target = (episode.SeriesId, episode.ParentIndexNumber, episode.SeriesName);
                break;
            case Season season:
                target = (season.SeriesId, season.IndexNumber, season.SeriesName);
                break;
            default:
                return BadRequest("Choose a season or an episode.");
        }

        if (!await CanDownloadAsync().ConfigureAwait(false))
        {
            return StatusCode(StatusCodes.Status403Forbidden, "You don't have permission to download subtitles.");
        }

        var language = LanguageCodes.ParseList(request.Language).FirstOrDefault();
        if (string.IsNullOrEmpty(language))
        {
            return BadRequest("Choose one language.");
        }

        var status = _seasonDownloads.Start(userId, target.SeriesId, target.Season, target.SeriesName, language, request.NoSdh, request.NoForced);
        if (status == null)
        {
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                $"You already have {SeasonDownloadService.MaxRunningJobsPerUser} season downloads running. Wait for one to finish or stop it.");
        }

        return Ok(status);
    }

    /// <summary>
    /// Gets the progress of a whole-season download.
    /// </summary>
    [HttpGet("SeasonDownload/{jobId}")]
    [Authorize]
    public ActionResult<SeasonJobStatus> GetSeasonDownload([FromRoute] Guid jobId)
    {
        if (!TryGetUserId(out var userId))
        {
            return NotFound();
        }

        var status = _seasonDownloads.Get(jobId, userId);
        return status == null ? NotFound() : Ok(status);
    }

    /// <summary>
    /// Stops a whole-season download after the current episode.
    /// </summary>
    [HttpPost("SeasonDownload/{jobId}/Cancel")]
    [Authorize]
    public ActionResult CancelSeasonDownload([FromRoute] Guid jobId)
    {
        if (!TryGetUserId(out var userId) || !_seasonDownloads.Cancel(jobId, userId))
        {
            return NotFound();
        }

        return NoContent();
    }
}
