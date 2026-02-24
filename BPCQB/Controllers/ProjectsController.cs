using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class ProjectsController : ControllerBase
{
    private readonly IProjectRepository _repo;

    public ProjectsController(IProjectRepository repo)
    {
        _repo = repo;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var projects = await _repo.GetProjectsAsync();
        return Ok(projects);
    }

    [HttpPost]
    public async Task<IActionResult> Post([FromBody] Project project)
    {
        if (string.IsNullOrEmpty(project.ProjectKey) || string.IsNullOrEmpty(project.Name))
            return BadRequest("ProjectKey and Name are required.");

        var id = await _repo.InsertProjectAsync(project);
        project.ProjectId = id;
        return CreatedAtAction(nameof(Get), new { id = id }, project);
    }
}
