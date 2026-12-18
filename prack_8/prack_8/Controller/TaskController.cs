using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using prack_8.Models;
using prack_8;
using Microsoft.EntityFrameworkCore;

namespace prack_8.Controller
{
    [ApiController]
    [Route("api/v1/tasks")]
    [Authorize]
    public class TaskController : ControllerBase
    {
        private readonly ApiJwtRefreshTaskDatebaseContext _context;

        public TaskController(ApiJwtRefreshTaskDatebaseContext context)
        {
            _context = context;
        }

        [HttpGet]
        public IActionResult GetTasks()
        {
            var login = User.Identity?.Name;

            var tasks = _context.Tasks.Where(task => task.OwnerLogin == login).ToList();

            return Ok(tasks);
        }

        [HttpPost]
        public IActionResult CreateTask([FromBody] CreateTaskRequest task)
        {
            var login = User.Identity?.Name;

            var newTask = new Task
            {
                Title = task.Title,
                Description = task.Description
            };

            newTask.OwnerLogin = login;
            newTask.IsCompleted = false;

            _context.Tasks.Add(newTask);
            _context.SaveChanges();

            return StatusCode(201, newTask);
        }

        [HttpGet("{id:int}")]
        public IActionResult GetTaskId(int id)
        {
            var task = _context.Tasks.Find(id);

            var login = User.Identity?.Name;
            if (task.OwnerLogin != login && !User.IsInRole("Admin"))
            {
                return Forbid();
            }

            return Ok(task);
        }


        [HttpPut("{id:int}")]
        public IActionResult PutTask(int id, [FromBody] PutTaskRequest putTask)
        {
            var task = _context.Tasks.Find(id);

            var login = User.Identity?.Name;
            if (task.OwnerLogin != login && !User.IsInRole("Admin"))
            {
                return Forbid();
            }

            task.Title = putTask.Title;
            task.Description = putTask.Description;
            task.IsCompleted = putTask.IsCompleted;

            _context.SaveChanges();

            return Ok(task);
        }


        [HttpDelete("{id:int}")]
        public IActionResult DeleteTask(int id)
        {
            var task = _context.Tasks.Find(id);

            var login = User.Identity?.Name;
            if (task.OwnerLogin != login && !User.IsInRole("Admin"))
            {
                return Forbid();
            }

            _context.Tasks.Remove(task);
            _context.SaveChanges();

            return NoContent();
        }

        [HttpGet("all")]
        [Authorize(Roles = "Admin")]
        public IActionResult GetAllTasks()
        {
            var tasks = _context.Tasks.ToList();
            return Ok(tasks);
        }
    }
}
