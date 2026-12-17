namespace OrderIngest.Api.Endpoints
{
    public static class HealthEndpoints
    {
        public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
        {
            app.MapGet("/health", () => Results.Ok(new
            {
                status = "Healthy",
                service = "OrderIngest.Api",
                timestampUtc = DateTime.UtcNow
            }))
            .WithName("HealthCheck");

            return app;
        }
    }
}
