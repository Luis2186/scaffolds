// =============================================================================
// BUILDER PATTERN — Complex object construction
// =============================================================================
// Use when: Object has many optional parameters, or construction involves
// multiple steps. Especially useful in TESTS for creating test data.
// =============================================================================

// --- 1. Test Data Builder (most common use in .NET) ---

public sealed class EmpresaBuilder
{
    private Rut _rut = Rut.Create("123456789012");
    private string _nombre = "Empresa Test S.A.";
    private string _nombreCorto = "TEST";
    private NaturalezaJuridica _naturaleza = NaturalezaJuridica.SA;
    private EstadoEmpresa _estado = EstadoEmpresa.Activa;
    private string? _representante = "Juan Perez";
    private Email? _emailPrimario = Email.Create("test@empresa.com.uy");
    private string? _codigoBPS;
    private string? _codigoBSE;
    private string? _codigoDGI;
    private string? _codigoMTSS;
    private readonly List<UnidadId> _unidades = [];
    private readonly List<LicitacionId> _licitaciones = [];

    // Fluent setters
    public EmpresaBuilder WithRut(string rut) { _rut = Rut.Create(rut); return this; }
    public EmpresaBuilder WithNombre(string nombre) { _nombre = nombre; return this; }
    public EmpresaBuilder WithNombreCorto(string corto) { _nombreCorto = corto; return this; }
    public EmpresaBuilder WithRepresentante(string rep) { _representante = rep; return this; }
    public EmpresaBuilder WithEmail(string email) { _emailPrimario = Email.Create(email); return this; }
    public EmpresaBuilder WithCodigoBPS(string cod) { _codigoBPS = cod; return this; }
    public EmpresaBuilder WithCodigoBSE(string cod) { _codigoBSE = cod; return this; }
    public EmpresaBuilder WithCodigoDGI(string cod) { _codigoDGI = cod; return this; }
    public EmpresaBuilder WithCodigoMTSS(string cod) { _codigoMTSS = cod; return this; }
    public EmpresaBuilder EnUnidad(UnidadId unidadId) { _unidades.Add(unidadId); return this; }
    public EmpresaBuilder EnLicitacion(LicitacionId licId) { _licitaciones.Add(licId); return this; }

    // State shortcuts
    public EmpresaBuilder Activa() { _estado = EstadoEmpresa.Activa; return this; }
    public EmpresaBuilder Inactiva() { _estado = EstadoEmpresa.Inactiva; return this; }
    public EmpresaBuilder DadaDeBaja() { _estado = EstadoEmpresa.Baja; return this; }

    // Presets (common test scenarios)
    public static EmpresaBuilder EmpresaDeLimpieza() => new EmpresaBuilder()
        .WithNombre("Limpieza Total SRL")
        .WithNombreCorto("LIMPTOT")
        .WithRut("210000000001");

    public static EmpresaBuilder EmpresaDeSeguridad() => new EmpresaBuilder()
        .WithNombre("Seguridad Nacional SA")
        .WithNombreCorto("SEGNAC")
        .WithRut("210000000002");

    // Build
    public Empresa Build()
    {
        var empresa = Empresa.Create(
            _rut, _nombre, _nombreCorto, _naturaleza,
            _representante, _emailPrimario);

        // Apply optional configurations
        if (_codigoBPS is not null) empresa.SetCodigoBPS(_codigoBPS);
        if (_codigoBSE is not null) empresa.SetCodigoBSE(_codigoBSE);
        if (_codigoDGI is not null) empresa.SetCodigoDGI(_codigoDGI);
        if (_codigoMTSS is not null) empresa.SetCodigoMTSS(_codigoMTSS);

        foreach (var unidadId in _unidades)
            empresa.AsignarAUnidad(unidadId);

        foreach (var licitacionId in _licitaciones)
            empresa.AsignarALicitacion(licitacionId);

        if (_estado != EstadoEmpresa.Activa)
            empresa.CambiarEstado(_estado);

        return empresa;
    }
}

// Usage in tests:
[Fact]
public async Task Should_Process_Documents_For_Active_Company()
{
    // Arrange
    var empresa = new EmpresaBuilder()
        .WithRut("210987654321")
        .WithNombre("ACME Corp")
        .EnUnidad(unidadId)
        .EnLicitacion(licitacionId)
        .Build();

    // Using preset
    var limpieza = EmpresaBuilder.EmpresaDeLimpieza()
        .EnUnidad(unidadId)
        .Build();
}

// --- 2. Persona Builder ---

public sealed class PersonaBuilder
{
    private CedulaIdentidad _ci = CedulaIdentidad.Create("12345678");
    private string _nombre = "Maria Garcia";
    private string? _telefono;
    private Email? _email;
    private DateTime _fechaNacimiento = new(1990, 1, 1);
    private Sexo _sexo = Sexo.Femenino;
    private readonly List<(EmpresaId, Cargo)> _vinculos = [];
    private readonly List<UnidadId> _unidades = [];

    public PersonaBuilder WithCI(string ci) { _ci = CedulaIdentidad.Create(ci); return this; }
    public PersonaBuilder WithNombre(string nombre) { _nombre = nombre; return this; }
    public PersonaBuilder WithEmail(string email) { _email = Email.Create(email); return this; }
    public PersonaBuilder NacidaEn(DateTime fecha) { _fechaNacimiento = fecha; return this; }
    public PersonaBuilder TrabajaEn(EmpresaId empresaId, Cargo cargo)
    {
        _vinculos.Add((empresaId, cargo));
        return this;
    }
    public PersonaBuilder ConfiguradaEnUnidad(UnidadId unidadId)
    {
        _unidades.Add(unidadId);
        return this;
    }

    public Persona Build()
    {
        var persona = Persona.Create(_ci, _nombre, _fechaNacimiento, _sexo);

        if (_email is not null) persona.SetEmail(_email);
        if (_telefono is not null) persona.SetTelefono(_telefono);

        foreach (var (empresaId, cargo) in _vinculos)
            persona.VincularConEmpresa(empresaId, cargo);

        foreach (var unidadId in _unidades)
            persona.ConfigurarEnUnidad(unidadId);

        return persona;
    }
}

// --- 3. Dynamic Query Builder (for Dapper queries) ---

public sealed class DynamicQueryBuilder
{
    private readonly StringBuilder _select;
    private readonly StringBuilder _from;
    private readonly List<string> _conditions = [];
    private readonly List<string> _joins = [];
    private readonly DynamicParameters _params = new();
    private string? _orderBy;
    private int? _limit;
    private int? _offset;

    public DynamicQueryBuilder(string baseSelect, string baseFrom)
    {
        _select = new StringBuilder(baseSelect);
        _from = new StringBuilder(baseFrom);
    }

    public DynamicQueryBuilder Where(string condition, string paramName, object value)
    {
        _conditions.Add(condition);
        _params.Add(paramName, value);
        return this;
    }

    public DynamicQueryBuilder WhereIf(bool condition, string clause, string paramName, object value)
    {
        if (condition) Where(clause, paramName, value);
        return this;
    }

    public DynamicQueryBuilder Join(string joinClause)
    {
        _joins.Add(joinClause);
        return this;
    }

    public DynamicQueryBuilder OrderBy(string column, bool descending = false)
    {
        _orderBy = descending ? $"{column} DESC" : column;
        return this;
    }

    public DynamicQueryBuilder Paginate(int page, int pageSize)
    {
        _offset = (page - 1) * pageSize;
        _limit = pageSize;
        return this;
    }

    public (string Sql, DynamicParameters Parameters) Build()
    {
        var sql = new StringBuilder();
        sql.Append(_select);
        sql.Append(' ');
        sql.Append(_from);

        foreach (var join in _joins)
            sql.Append($" {join}");

        if (_conditions.Count > 0)
            sql.Append($" WHERE {string.Join(" AND ", _conditions)}");

        if (_orderBy is not null)
            sql.Append($" ORDER BY {_orderBy}");

        if (_limit.HasValue)
            sql.Append($" LIMIT {_limit.Value}");

        if (_offset.HasValue)
            sql.Append($" OFFSET {_offset.Value}");

        return (sql.ToString(), _params);
    }
}

// Usage:
var (sql, parameters) = new DynamicQueryBuilder(
        "SELECT e.id, e.rut, e.nombre, e.estado",
        "FROM org.empresas e")
    .Join("INNER JOIN org.empresas_unidades eu ON e.id = eu.empresa_id")
    .Where("eu.unidad_id = @UnidadId", "UnidadId", unidadId.Value)
    .WhereIf(soloActivas, "e.estado = @Estado", "Estado", (int)EstadoEmpresa.Activa)
    .WhereIf(!string.IsNullOrEmpty(busqueda), "e.nombre ILIKE @Busqueda", "Busqueda", $"%{busqueda}%")
    .OrderBy("e.nombre")
    .Paginate(page: 1, pageSize: 20)
    .Build();

var empresas = await connection.QueryAsync<EmpresaResponse>(sql, parameters);
