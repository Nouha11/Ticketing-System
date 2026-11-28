using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using TicketingApi.Controllers;
using TicketingApi.Data;
using TicketingApi.Models;
using TicketingApi.Services;

namespace TicketingApi.Tests;

public class TicketsControllerTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<ITicketAnalysisService> _analysisMock;
    private readonly TicketsController _controller;

    public TicketsControllerTests()
    {
        // Use a unique database name per test instance so tests are isolated
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _db = new AppDbContext(options);
        _analysisMock = new Mock<ITicketAnalysisService>();
        _controller = new TicketsController(_db, _analysisMock.Object);
    }

    public void Dispose() => _db.Dispose();

    // ── Requirement 4.2: AI fields are set when service returns a result ───────

    [Fact]
    public async Task Create_WhenAnalysisReturnsResult_SetsAiFieldsOnTicket()
    {
        _analysisMock
            .Setup(s => s.AnalyzeAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new AnalysisResult("Software", "High", "Restart the service"));

        var ticket = new Ticket { Title = "App crash", Description = "App crashes on startup" };

        var actionResult = await _controller.Create(ticket);

        // Assert action result
        var created = Assert.IsType<CreatedAtActionResult>(actionResult);
        var saved = Assert.IsType<Ticket>(created.Value);

        Assert.Equal("Software", saved.AiCategory);
        Assert.Equal("High", saved.AiPriority);
        Assert.Equal("Restart the service", saved.AiSuggestedSolution);

        // Also verify the row in the DB
        var fromDb = await _db.Tickets.FirstAsync();
        Assert.Equal("Software", fromDb.AiCategory);
        Assert.Equal("High", fromDb.AiPriority);
        Assert.Equal("Restart the service", fromDb.AiSuggestedSolution);
    }

    // ── Requirement 4.3: ticket saved with null AI fields when service returns null

    [Fact]
    public async Task Create_WhenAnalysisReturnsNull_SavesTicketWithNullAiFields()
    {
        _analysisMock
            .Setup(s => s.AnalyzeAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((AnalysisResult?)null);

        var ticket = new Ticket { Title = "VPN issue", Description = "Cannot connect to VPN" };

        var actionResult = await _controller.Create(ticket);

        var created = Assert.IsType<CreatedAtActionResult>(actionResult);
        var saved = Assert.IsType<Ticket>(created.Value);

        Assert.Null(saved.AiCategory);
        Assert.Null(saved.AiPriority);
        Assert.Null(saved.AiSuggestedSolution);

        // Also verify the row in the DB
        var fromDb = await _db.Tickets.FirstAsync();
        Assert.Null(fromDb.AiCategory);
        Assert.Null(fromDb.AiPriority);
        Assert.Null(fromDb.AiSuggestedSolution);
    }

    // ── Requirement 4.1: AnalyzeAsync is called with the ticket's title and description

    [Fact]
    public async Task Create_CallsAnalyzeWithExactTitleAndDescription()
    {
        const string expectedTitle = "Printer not working";
        const string expectedDescription = "The office printer on floor 3 is offline";

        _analysisMock
            .Setup(s => s.AnalyzeAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((AnalysisResult?)null);

        var ticket = new Ticket { Title = expectedTitle, Description = expectedDescription };

        await _controller.Create(ticket);

        _analysisMock.Verify(
            s => s.AnalyzeAsync(expectedTitle, expectedDescription),
            Times.Once);
    }
}
