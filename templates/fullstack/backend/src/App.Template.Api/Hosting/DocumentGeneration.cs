using System.Reflection;

namespace App.Template.Api.Hosting;

/// <summary>Building the project starts the API to write openapi/v1.json. That start must not need, or change, a database.</summary>
internal static class DocumentGeneration
{
    public static void SupportDocumentGeneration(this WebApplicationBuilder builder)
    {
        // The program of Microsoft.Extensions.ApiDescription.Server.
        if (Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider")
        {
            return;
        }

        // Whatever the machine has configured: Development would apply the migrations.
        builder.Environment.EnvironmentName = Environments.Production;
        builder.Configuration["ConnectionStrings:Default"] = "Host=not-used";
    }
}
