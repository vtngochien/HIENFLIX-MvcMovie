using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using _88231020183_VoThiNgocHien.Data;
using _88231020183_VoThiNgocHien.Extension;
using _88231020183_VoThiNgocHien.Models;

namespace _88231020183_VoThiNgocHien.Controllers;

public class MoviesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _env;

    public MoviesController(ApplicationDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    // Lưu file ảnh vào wwwroot/images, trả về đường dẫn để lưu trong CSDL
    private async Task<string> SaveImageAsync(IFormFile file)
    {
        if (file == null || file.Length == 0) return null;

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" }.Contains(ext)) return null;

        var folder = Path.Combine(_env.WebRootPath, "images");
        Directory.CreateDirectory(folder);

        var fileName = Guid.NewGuid().ToString("N") + ext;
        using var stream = System.IO.File.Create(Path.Combine(folder, fileName));
        await file.CopyToAsync(stream);

        return "/images/" + fileName;
    }

    // GET: Movies (có hỗ trợ tìm kiếm & lọc thể loại)
    public async Task<IActionResult> Index(string searchString, int? genreId)
    {
        var movies = _context.Movies.Include(m => m.GenreObj).AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchString))
        {
            movies = movies.Where(m => m.Title.Contains(searchString) ||
                                       (m.Summary != null && m.Summary.Contains(searchString)));
        }

        if (genreId.HasValue && genreId.Value > 0)
        {
            movies = movies.Where(m => m.GenreID == genreId.Value);
        }

        ViewData["Genres"] = new SelectList(_context.Genres, "ID", "Name", genreId);
        ViewData["CurrentSearch"] = searchString;
        ViewData["CurrentGenre"] = genreId;

        return View(await movies.ToListAsync());
    }

    // GET: Movies/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var movie = await _context.Movies
            .Include(m => m.GenreObj)
            .FirstOrDefaultAsync(m => m.ID == id);

        if (movie == null) return NotFound();

        return View(movie);
    }

    // GET: Movies/Create
    public IActionResult Create()
    {
        ViewData["GenreID"] = new SelectList(_context.Genres, "ID", "Name");
        return View();
    }

    // POST: Movies/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Movie movie)
    {
        if (ModelState.IsValid)
        {
            movie.PicturePath = await SaveImageAsync(movie.PictureUpload) ?? "/images/no-image.jpg";
            _context.Add(movie);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        ViewData["GenreID"] = new SelectList(_context.Genres, "ID", "Name", movie.GenreID);
        return View(movie);
    }

    // GET: Movies/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var movie = await _context.Movies.FindAsync(id);
        if (movie == null) return NotFound();

        ViewData["GenreID"] = new SelectList(_context.Genres, "ID", "Name", movie.GenreID);
        return View(movie);
    }

    // POST: Movies/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Movie movie)
    {
        if (id != movie.ID) return NotFound();

        if (ModelState.IsValid)
        {
            try
            {
                var newPath = await SaveImageAsync(movie.PictureUpload);
                if (newPath != null)
                {
                    movie.PicturePath = newPath;
                }
                else if (string.IsNullOrEmpty(movie.PicturePath))
                {
                    movie.PicturePath = "/images/no-image.jpg";
                }

                _context.Update(movie);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!MovieExists(movie.ID))
                    return NotFound();
                else
                    throw;
            }
            return RedirectToAction(nameof(Index));
        }

        ViewData["GenreID"] = new SelectList(_context.Genres, "ID", "Name", movie.GenreID);
        return View(movie);
    }

    // GET: Movies/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var movie = await _context.Movies
            .Include(m => m.GenreObj)
            .FirstOrDefaultAsync(m => m.ID == id);

        if (movie == null) return NotFound();

        return View(movie);
    }

    // POST: Movies/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var movie = await _context.Movies.FindAsync(id);
        if (movie != null)
        {
            _context.Movies.Remove(movie);
            await _context.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }

    private bool MovieExists(int id)
    {
        return _context.Movies.Any(e => e.ID == id);
    }

    // ================= GIỎ HÀNG & THANH TOÁN =================

    // Thêm phim vào giỏ hàng (Session)
    public IActionResult AddToCart(int id)
    {
        var movie = _context.Movies.FirstOrDefault(x => x.ID == id);
        if (movie == null)
        {
            return RedirectToAction(nameof(Index));
        }

        var hoaDon = HttpContext.Session.Get<HoaDon>("HoaDon");
        var chiTiet = hoaDon.ChiTietHoaDons.FirstOrDefault(x => x.MaMovie == id);

        if (chiTiet == null)
        {
            chiTiet = new ChiTietHoaDon
            {
                MaMovie = id,
                MovieObj = movie,
                SoLuong = 1
            };
            hoaDon.ChiTietHoaDons.Add(chiTiet);
        }
        else
        {
            chiTiet.SoLuong++;
        }

        hoaDon.TongTien = hoaDon.ChiTietHoaDons.Sum(x => x.SoLuong * x.MovieObj.Price);
        HttpContext.Session.Set("HoaDon", hoaDon);

        return View(hoaDon);
    }

    // Xóa phim khỏi giỏ hàng
    public IActionResult RemoveFromCart(int maMovies)
    {
        var hoaDon = HttpContext.Session.Get<HoaDon>("HoaDon");
        var chiTiet = hoaDon.ChiTietHoaDons.FirstOrDefault(x => x.MaMovie == maMovies);

        if (chiTiet != null)
        {
            hoaDon.ChiTietHoaDons.Remove(chiTiet);
        }

        hoaDon.TongTien = hoaDon.ChiTietHoaDons.Sum(x => x.SoLuong * x.MovieObj.Price);
        HttpContext.Session.Set("HoaDon", hoaDon);

        return View("AddToCart", hoaDon);
    }

    // GET: Movies/Checkout
    public IActionResult Checkout()
    {
        return View(new ShippingDetail());
    }

    // POST: Movies/Checkout
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(ShippingDetail detail)
    {
        var hoaDon = HttpContext.Session.Get<HoaDon>("HoaDon");
        if (hoaDon.ChiTietHoaDons.Count == 0)
        {
            ModelState.AddModelError("", "Giỏ hàng của bạn đang trống!");
        }

        if (ModelState.IsValid)
        {
            var order = new HoaDon
            {
                NgayLap = DateTime.Now,
                TongTien = hoaDon.TongTien
            };

            foreach (var ct in hoaDon.ChiTietHoaDons)
            {
                order.ChiTietHoaDons.Add(new ChiTietHoaDon
                {
                    MaMovie = ct.MaMovie,
                    SoLuong = ct.SoLuong
                });
            }

            _context.HoaDons.Add(order);
            _context.ShippingDetails.Add(detail);
            await _context.SaveChangesAsync();

            HttpContext.Session.Remove("HoaDon");
            return View("CheckoutCompleted");
        }

        return View(detail);
    }
}