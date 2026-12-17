// =============================================================================
// SPECIFICATION PATTERN — Composable query filters for repositories
// =============================================================================
// Use when: Repository has many query methods with different filter combinations.
// Avoids: 10+ methods like GetActiveByUnit, GetActiveByUnitAndPeriod, etc.
// =============================================================================

// --- 1. Base Specification (in Domain layer) ---

public abstract class Specification<T> where T : class
{
    public abstract Expression<Func<T, bool>> ToExpression();

    // Combinators
    public Specification<T> And(Specification<T> other)
        => new AndSpecification<T>(this, other);

    public Specification<T> Or(Specification<T> other)
        => new OrSpecification<T>(this, other);

    public Specification<T> Not()
        => new NotSpecification<T>(this);

    // Implicit conversion to Expression for EF Core
    public static implicit operator Expression<Func<T, bool>>(Specification<T> spec)
        => spec.ToExpression();
}

// --- 2. Combinators ---

internal sealed class AndSpecification<T> : Specification<T> where T : class
{
    private readonly Specification<T> _left;
    private readonly Specification<T> _right;

    public AndSpecification(Specification<T> left, Specification<T> right)
    {
        _left = left;
        _right = right;
    }

    public override Expression<Func<T, bool>> ToExpression()
    {
        var leftExpr = _left.ToExpression();
        var rightExpr = _right.ToExpression();

        var parameter = Expression.Parameter(typeof(T));
        var body = Expression.AndAlso(
            Expression.Invoke(leftExpr, parameter),
            Expression.Invoke(rightExpr, parameter));

        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }
}

internal sealed class OrSpecification<T> : Specification<T> where T : class
{
    private readonly Specification<T> _left;
    private readonly Specification<T> _right;

    public OrSpecification(Specification<T> left, Specification<T> right)
    {
        _left = left;
        _right = right;
    }

    public override Expression<Func<T, bool>> ToExpression()
    {
        var leftExpr = _left.ToExpression();
        var rightExpr = _right.ToExpression();

        var parameter = Expression.Parameter(typeof(T));
        var body = Expression.OrElse(
            Expression.Invoke(leftExpr, parameter),
            Expression.Invoke(rightExpr, parameter));

        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }
}

internal sealed class NotSpecification<T> : Specification<T> where T : class
{
    private readonly Specification<T> _inner;

    public NotSpecification(Specification<T> inner) => _inner = inner;

    public override Expression<Func<T, bool>> ToExpression()
    {
        var innerExpr = _inner.ToExpression();
        var parameter = Expression.Parameter(typeof(T));
        var body = Expression.Not(Expression.Invoke(innerExpr, parameter));
        return Expression.Lambda<Func<T, bool>>(body, parameter);
    }
}

// --- 3. Concrete Specifications (in Domain layer, next to the entity) ---

// Empresa specifications
public sealed class EmpresaActivaSpec : Specification<Empresa>
{
    public override Expression<Func<Empresa, bool>> ToExpression()
        => e => e.Estado == EstadoEmpresa.Activa && !e.IsDeleted;
}

public sealed class EmpresaEnUnidadSpec : Specification<Empresa>
{
    private readonly UnidadId _unidadId;
    public EmpresaEnUnidadSpec(UnidadId unidadId) => _unidadId = unidadId;

    public override Expression<Func<Empresa, bool>> ToExpression()
        => e => e.EmpresaUnidades.Any(eu => eu.UnidadId == _unidadId);
}

public sealed class EmpresaConRutSpec : Specification<Empresa>
{
    private readonly Rut _rut;
    public EmpresaConRutSpec(Rut rut) => _rut = rut;

    public override Expression<Func<Empresa, bool>> ToExpression()
        => e => e.Rut == _rut;
}

// Certificado specifications
public sealed class CertificadoVigente : Specification<CertificadoBPS>
{
    public override Expression<Func<CertificadoBPS, bool>> ToExpression()
        => c => c.FechaVencimiento > DateTime.Today;
}

public sealed class CertificadoPorVencer : Specification<CertificadoBPS>
{
    private readonly int _diasAnticipacion;
    public CertificadoPorVencer(int dias) => _diasAnticipacion = dias;

    public override Expression<Func<CertificadoBPS, bool>> ToExpression()
        => c => c.FechaVencimiento <= DateTime.Today.AddDays(_diasAnticipacion)
              && c.FechaVencimiento > DateTime.Today;
}

public sealed class CertificadoVencido : Specification<CertificadoBPS>
{
    public override Expression<Func<CertificadoBPS, bool>> ToExpression()
        => c => c.FechaVencimiento <= DateTime.Today;
}

public sealed class CertificadoDeEmpresa : Specification<CertificadoBPS>
{
    private readonly EmpresaId _empresaId;
    public CertificadoDeEmpresa(EmpresaId id) => _empresaId = id;

    public override Expression<Func<CertificadoBPS, bool>> ToExpression()
        => c => c.EmpresaId == _empresaId;
}

// --- 4. Repository Interface (in Domain layer) ---

public interface IRepository<T> where T : class
{
    Task<T?> FirstOrDefaultAsync(Specification<T> spec, CancellationToken ct);
    Task<List<T>> ListAsync(Specification<T> spec, CancellationToken ct);
    Task<int> CountAsync(Specification<T> spec, CancellationToken ct);
    Task<bool> AnyAsync(Specification<T> spec, CancellationToken ct);
    void Add(T entity);
    void Update(T entity);
}

// --- 5. Repository Implementation (in Infrastructure layer) ---

internal sealed class EfRepository<T> : IRepository<T> where T : class
{
    private readonly DbContext _context;

    public EfRepository(DbContext context) => _context = context;

    public async Task<T?> FirstOrDefaultAsync(
        Specification<T> spec, CancellationToken ct)
    {
        return await _context.Set<T>()
            .Where(spec.ToExpression())
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<T>> ListAsync(
        Specification<T> spec, CancellationToken ct)
    {
        return await _context.Set<T>()
            .Where(spec.ToExpression())
            .ToListAsync(ct);
    }

    public async Task<int> CountAsync(
        Specification<T> spec, CancellationToken ct)
    {
        return await _context.Set<T>()
            .CountAsync(spec.ToExpression(), ct);
    }

    public async Task<bool> AnyAsync(
        Specification<T> spec, CancellationToken ct)
    {
        return await _context.Set<T>()
            .AnyAsync(spec.ToExpression(), ct);
    }

    public void Add(T entity) => _context.Set<T>().Add(entity);
    public void Update(T entity) => _context.Set<T>().Update(entity);
}

// --- 6. Usage in Application Layer ---

// In a query handler:
internal sealed class ListEmpresasActivasDeUnidadQueryHandler
    : IQueryHandler<ListEmpresasActivasDeUnidadQuery, List<EmpresaResponse>>
{
    private readonly IRepository<Empresa> _repository;

    public async Task<Result<List<EmpresaResponse>>> Handle(
        ListEmpresasActivasDeUnidadQuery query,
        CancellationToken ct)
    {
        // Compose specifications
        var spec = new EmpresaActivaSpec()
            .And(new EmpresaEnUnidadSpec(query.UnidadId));

        var empresas = await _repository.ListAsync(spec, ct);

        return empresas
            .Select(e => new EmpresaResponse(e.Id, e.Rut, e.Nombre))
            .ToList();
    }
}

// Finding certificates about to expire for a company:
var spec = new CertificadoDeEmpresa(empresaId)
    .And(new CertificadoPorVencer(dias: 30));

var certificados = await _certRepo.ListAsync(spec, ct);
