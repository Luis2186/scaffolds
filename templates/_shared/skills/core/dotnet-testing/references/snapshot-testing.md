# Snapshot Testing (Verify)

Approval/snapshot testing for complex or large output objects using the [Verify](https://github.com/VerifyTests/Verify) library.

## When to Use

Use Verify when the thing you're asserting is complex enough that writing a manual `BeEquivalentTo(new X(...))` tree is harder to read and maintain than eyeballing a diff. Ideal for:

- Complex response objects with many fields
- GraphQL responses
- Reports or formatted output
- JSON/XML payloads

Do NOT use Verify for simple assertions or as a substitute for standard `Should().Be(...)` checks.

## Setup

```xml
<PackageReference Include="Verify.Xunit" Version="*" />
```

## Basic Usage

```csharp
[Fact]
public async Task GetOrderById_ShouldMatchSnapshot()
{
    // Arrange
    var orderService = new OrderService();

    // Act
    var result = await orderService.GetOrderById(1);

    // Assert — single line replaces the whole BeEquivalentTo tree
    await Verify(result);
}
```

On first run Verify saves `OrderServiceTests.GetOrderById_ShouldMatchSnapshot.verified.txt`. On subsequent runs it diffs against that file.

## Handling Non-Deterministic Values

Scrub fields that change between runs (generated IDs, timestamps, random values):

```csharp
await Verify(shipmentResponse)
    .IgnoreMember<ShipmentResponse>(x => x.Number);   // Number is random EAN8
```

For dates/times, Verify ships built-in scrubbers:

```csharp
await Verify(result)
    .ScrubMember<MyResponse>(x => x.CreatedAt);
```

## Parameterized Snapshots

Each combination generates its own `.verified.txt`:

```csharp
[Theory]
[InlineData(ShipmentStatus.Created)]
[InlineData(ShipmentStatus.Delivered)]
public async Task GetShipment_ShouldMatchSnapshot(ShipmentStatus status)
{
    var result = BuildShipment(status);
    await Verify(result).UseParameters(status);
}
// Produces: ...GetShipment_ShouldMatchSnapshot.Created.verified.txt
//           ...GetShipment_ShouldMatchSnapshot.Delivered.verified.txt
```

## Snapshot Location

By default snapshots land next to the test file. Move them to a dedicated folder to keep the tree tidy:

```csharp
// In test constructor OR WebApplicationFactory setup
Verifier.DerivePathInfo(
    (sourceFile, projectDirectory, type, method) => new PathInfo(
        directory: Path.Combine(projectDirectory, "verify_files"),
        typeName: type.Name,
        methodName: method.Name));
```

Commit the `.verified.txt` files to source control. They are the expected output contract.

## Accept-the-First-Snapshot Workflow

```
1. Write the test and call await Verify(result).
2. Run — the test WILL fail (no .verified file yet). This is expected.
3. Verify opens your diff tool showing the received output.
4. Review: if the output is correct, accept/copy received → verified.
5. Re-run — test passes.
6. Commit the .verified.txt file.
```

When the SUT changes intentionally: re-run, review the diff, accept if correct, commit.
When the SUT changes accidentally: the test catches it — investigate before accepting.

## Strict TDD Caveat

**The first run of a snapshot test always fails.** There is no `.verified.txt` file yet, so Verify cannot compare anything. This is by design, but it means:

- Snapshot tests do NOT fit the classic red-green TDD inner loop.
- Do not write a snapshot test as your "red" step; write a concrete assertion first, then optionally replace it with Verify once the behavior is stable.
- Snapshot tests are most valuable AFTER the feature works correctly — they lock the output against future regressions.
- In Strict TDD Mode: write the handler test with normal assertions (red → green), then introduce a snapshot test as a separate, additive step once the feature is passing.

In short: Verify is a regression guard, not a TDD driver.
