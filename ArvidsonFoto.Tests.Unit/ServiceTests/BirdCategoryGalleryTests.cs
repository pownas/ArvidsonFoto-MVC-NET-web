using ArvidsonFoto.Core.Data;
using ArvidsonFoto.Core.Models;
using ArvidsonFoto.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace ArvidsonFoto.Tests.Unit.ServiceTests;

public class BirdCategoryGalleryTests
{
    [Fact]
    public void FaglarCategoryIdOne_IncludesImagesFromNestedCategoriesAlongsideDirectMatches()
    {
        var options = new DbContextOptionsBuilder<ArvidsonFotoCoreDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var dbContext = new ArvidsonFotoCoreDbContext(options);
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());

        dbContext.TblMenus.AddRange(
            new TblMenu { Id = 1, MenuCategoryId = 1, MenuParentCategoryId = 0, MenuDisplayName = "Fåglar", MenuUrlSegment = "faglar" },
            new TblMenu { Id = 2, MenuCategoryId = 10, MenuParentCategoryId = 1, MenuDisplayName = "Tättingar", MenuUrlSegment = "tattingar" },
            new TblMenu { Id = 3, MenuCategoryId = 11, MenuParentCategoryId = 10, MenuDisplayName = "Kråkfåglar", MenuUrlSegment = "krakfaglar" },
            new TblMenu { Id = 4, MenuCategoryId = 12, MenuParentCategoryId = 11, MenuDisplayName = "Nötkråka", MenuUrlSegment = "notkraka" },
            new TblMenu { Id = 5, MenuCategoryId = 20, MenuParentCategoryId = 0, MenuDisplayName = "Däggdjur", MenuUrlSegment = "daggdjur" });
        dbContext.TblImages.AddRange(
            new TblImage { Id = 1, ImageId = 100, ImageMainFamilyId = 10, ImageFamilyId = 11, ImageCategoryId = 12, ImageUrlName = "nested-1" },
            new TblImage { Id = 2, ImageId = 101, ImageMainFamilyId = 10, ImageFamilyId = 11, ImageCategoryId = 12, ImageUrlName = "nested-2" },
            new TblImage { Id = 3, ImageId = 102, ImageMainFamilyId = 1, ImageFamilyId = 11, ImageCategoryId = 12, ImageUrlName = "direct-match-and-nested" },
            new TblImage { Id = 4, ImageId = 103, ImageCategoryId = 20, ImageUrlName = "unrelated" });
        dbContext.SaveChanges();

        var categoryService = new ApiCategoryService(NullLogger<ApiCategoryService>.Instance, dbContext, memoryCache);
        var imageService = new ApiImageService(
            NullLogger<ApiImageService>.Instance,
            dbContext,
            new ConfigurationBuilder().Build(),
            categoryService);

        Assert.Equal(3, imageService.GetCountedCategoryId(1));
        Assert.Equal([100, 101, 102], imageService.GetImagesByCategoryID(1).Select(image => image.ImageId).Order());
        Assert.Equal([102, 101], imageService.GetImagesByCategoryIDPaginated(1, 1, 2).Select(image => image.ImageId));
        Assert.Equal([100], imageService.GetImagesByCategoryIDPaginated(1, 2, 2).Select(image => image.ImageId));
    }
}