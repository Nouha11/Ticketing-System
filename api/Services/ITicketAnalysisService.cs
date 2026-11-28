using TicketingApi.Models;

namespace TicketingApi.Services;

public interface ITicketAnalysisService
{
    Task<AnalysisResult?> AnalyzeAsync(string title, string description);
}
