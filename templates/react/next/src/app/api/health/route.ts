// Answers while the server is alive, without rendering a page or calling anything. The container's health check uses it.
export function GET() {
  return Response.json({ status: "ok" });
}
