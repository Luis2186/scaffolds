// =============================================================================
// STRATEGY PATTERN — Document Processing (from SGP project context)
// =============================================================================
// Use when: Multiple implementations of the same behavior, resolved at runtime.
// Real example: Processing different document types (BPS, MTSS, Recibo, etc.)
// =============================================================================

// --- 1. Contract (in Application layer) ---

public interface IDocumentProcessingStrategy
{
    string DocumentType { get; }
    Task<Result> ProcessAsync(StagingDocumento staging, Archivo archivo, CancellationToken ct);
}

// --- 2. Implementations (in Application layer, one per document type) ---

internal sealed class BPSDocumentProcessor : IDocumentProcessingStrategy
{
    private readonly INominaBPSRepository _repository;
    private readonly IUnitOfWork _unitOfWork;

    public string DocumentType => "BPS";

    public BPSDocumentProcessor(
        INominaBPSRepository repository,
        IUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> ProcessAsync(
        StagingDocumento staging,
        Archivo archivo,
        CancellationToken ct)
    {
        var contenido = staging.DeserializeTo<ContenidoBPS>();
        if (contenido is null)
            return Result.Failure(DocumentErrors.InvalidStagingContent);

        var nomina = NominaBPS.CreateFromExtraction(
            archivo.EmpresaId,
            contenido.AnioMes,
            contenido.MontoTotalImponible,
            contenido.Detalles);

        _repository.Add(nomina);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

internal sealed class MTSSDocumentProcessor : IDocumentProcessingStrategy
{
    public string DocumentType => "MTSS";
    // ... same pattern, different entity
}

internal sealed class ReciboDocumentProcessor : IDocumentProcessingStrategy
{
    public string DocumentType => "RECIBO";
    // ... same pattern, publishes ReciboSueldoProcesadoIntegrationEvent
}

// --- 3. Factory (in Application layer) ---

internal sealed class DocumentProcessingStrategyFactory
{
    private readonly IEnumerable<IDocumentProcessingStrategy> _strategies;

    public DocumentProcessingStrategyFactory(
        IEnumerable<IDocumentProcessingStrategy> strategies)
    {
        _strategies = strategies;
    }

    public Result<IDocumentProcessingStrategy> GetStrategy(string documentType)
    {
        var strategy = _strategies.FirstOrDefault(
            s => s.DocumentType.Equals(documentType, StringComparison.OrdinalIgnoreCase));

        return strategy is not null
            ? Result<IDocumentProcessingStrategy>.Success(strategy)
            : Result<IDocumentProcessingStrategy>.Failure(
                DocumentErrors.UnsupportedDocumentType(documentType));
    }
}

// --- 4. Registration (in DependencyInjection.cs) ---

// Option A: Register each strategy individually
services.AddTransient<IDocumentProcessingStrategy, BPSDocumentProcessor>();
services.AddTransient<IDocumentProcessingStrategy, MTSSDocumentProcessor>();
services.AddTransient<IDocumentProcessingStrategy, ReciboDocumentProcessor>();
// IEnumerable<IDocumentProcessingStrategy> will inject ALL implementations

// Option B: Auto-register with Scrutor (scan assembly)
services.Scan(scan => scan
    .FromAssemblyOf<BPSDocumentProcessor>()
    .AddClasses(classes => classes.AssignableTo<IDocumentProcessingStrategy>())
    .AsImplementedInterfaces()
    .WithTransientLifetime());

services.AddScoped<DocumentProcessingStrategyFactory>();

// --- 5. Usage in Command Handler ---

internal sealed class ProcessArchivoCommandHandler
    : ICommandHandler<ProcessArchivoCommand>
{
    private readonly DocumentProcessingStrategyFactory _factory;
    private readonly IArchivoRepository _archivoRepository;

    public async Task<Result> Handle(
        ProcessArchivoCommand command,
        CancellationToken ct)
    {
        var archivo = await _archivoRepository.GetByIdAsync(command.ArchivoId, ct);
        if (archivo is null)
            return Result.Failure(ArchivoErrors.NotFound(command.ArchivoId));

        var strategyResult = _factory.GetStrategy(archivo.TipoDocumento.Nombre);
        if (strategyResult.IsFailure)
            return Result.Failure(strategyResult.Error);

        return await strategyResult.Value.ProcessAsync(
            archivo.Staging, archivo, ct);
    }
}
