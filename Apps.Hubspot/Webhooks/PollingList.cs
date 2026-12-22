using Apps.Hubspot.Api;
using Apps.Hubspot.Constants;
using Apps.Hubspot.Extensions;
using Apps.Hubspot.Invocables;
using Apps.Hubspot.Models.Dtos.Blogs.Posts;
using Apps.Hubspot.Models.Dtos.Emails;
using Apps.Hubspot.Models.Dtos.Forms;
using Apps.Hubspot.Models.Dtos.Pages;
using Apps.Hubspot.Models.Requests;
using Apps.Hubspot.Models.Requests.Content;
using Apps.Hubspot.Models.Requests.Emails;
using Apps.Hubspot.Models.Responses;
using Apps.Hubspot.Models.Responses.Content;
using Apps.Hubspot.Models.Responses.Pages;
using Apps.Hubspot.Utils.Converters;
using Apps.Hubspot.Webhooks.Models;
using Blackbird.Applications.Sdk.Common;
using Blackbird.Applications.Sdk.Common.Invocation;
using Blackbird.Applications.Sdk.Common.Polling;
using Blackbird.Applications.Sdk.Utils.Extensions.String;
using Blackbird.Applications.SDK.Blueprints;
using RestSharp;

namespace Apps.Hubspot.Webhooks;

[PollingEventList]
public class PollingList(InvocationContext invocationContext) : HubSpotInvocable(invocationContext)
{
    private const string UpdatedPollingEvent = "updated";
    private const string CreatedPollingEvent = "created";

    [BlueprintEventDefinition(BlueprintEvent.ContentCreatedOrUpdated)]
    [PollingEvent("On content created or updated",
        Description =
            "Triggered at specified intervals for content created or updated since the previous poll. Each content item starts its own flight"), MultipleEvents]
    public async Task<PollingEventResponse<PageMemory, List<MetadataPollingDto>>> OnContentCreatedOrUpdated(
        PollingEventRequest<PageMemory> request, 
        [PollingEventParameter] LanguageRequest languageRequest,
        [PollingEventParameter] ContentTypesOptionalFilter contentTypesFilter)
    {
        if(request.Memory is null || request.Memory.LastPollingTime is null)
        {
            return new PollingEventResponse<PageMemory, List<MetadataPollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        var metadata = new List<MetadataPollingDto>();
        
        var blogPosts = await OnBlogPostsCreatedOrUpdated(request, languageRequest);
        if (blogPosts.FlyBird && blogPosts.Result != null)
        {
            if(contentTypesFilter.ContentTypes == null || contentTypesFilter.ContentTypes.Contains(ContentTypes.Blog))
            {
                metadata.AddRange(blogPosts.Result.Select(x => new MetadataPollingDto
                {
                    ContentId = x.Id,
                    Language = x.Language,
                    Title = x.Name,
                    State = x.CurrentState,
                    Published = x.CurrentlyPublished,
                    CreatedAt = StringToDateTimeConverter.ToDateTime(x.Created),
                    UpdatedAt = StringToDateTimeConverter.ToDateTime(x.Updated),
                    Type = ContentTypes.Blog,
                    EventType = x.EventType,
                    Url = x.Url,
                    Domain = x.Domain,
                    Slug = x.Slug,
                    TranslatedFromId = x.TranslatedFromId,
                    UpdatedByUserId = x.UpdatedById
                }));
            }
        }
        
        var sitePages = await OnSitePageCreatedOrUpdated(request, languageRequest);
        if (sitePages.FlyBird && sitePages.Result != null)
        {
            if(contentTypesFilter.ContentTypes == null || contentTypesFilter.ContentTypes.Contains(ContentTypes.SitePage))
            {
                metadata.AddRange(sitePages.Result.Select(x => new MetadataPollingDto
                {
                    ContentId = x.Id,
                    Language = x.Language,
                    Title = x.Name,
                    State = x.CurrentState,
                    Published = x.Published,
                    CreatedAt = StringToDateTimeConverter.ToDateTime(x.Created),
                    UpdatedAt = StringToDateTimeConverter.ToDateTime(x.Updated),
                    Type = ContentTypes.SitePage,
                    EventType = x.EventType,
                    Url = x.Url,
                    Domain = x.Domain,
                    Slug = x.Slug,
                    TranslatedFromId = x.TranslatedFromId,
                    UpdatedByUserId = x.UpdatedById
                }));
            }
        }
        
        var landingPages = await OnLandingPageCreatedOrUpdated(request, languageRequest);
        if (landingPages.FlyBird && landingPages.Result != null)
        {
            if(contentTypesFilter.ContentTypes == null || contentTypesFilter.ContentTypes.Contains(ContentTypes.LandingPage))
            {
                metadata.AddRange(landingPages.Result.Select(x => new MetadataPollingDto
                {
                    ContentId = x.Id,
                    Language = x.Language,
                    Title = x.Name,
                    State = x.CurrentState,
                    Published = x.Published,
                    CreatedAt = StringToDateTimeConverter.ToDateTime(x.Created),
                    UpdatedAt = StringToDateTimeConverter.ToDateTime(x.Updated),
                    Type = ContentTypes.LandingPage,
                    EventType = x.EventType,
                    Url = x.Url,
                    Domain = x.Domain,
                    Slug = x.Slug,
                    TranslatedFromId = x.TranslatedFromId,
                    UpdatedByUserId = x.UpdatedById
                }));
            }
        }
        
        var marketingForms = await OnMarketingFormsCreatedOrUpdated(request, languageRequest);
        if (marketingForms.FlyBird && marketingForms.Result != null)
        {
            if(contentTypesFilter.ContentTypes == null || contentTypesFilter.ContentTypes.Contains(ContentTypes.Form))
            {
                metadata.AddRange(marketingForms.Result.Select(x => new MetadataPollingDto
                {
                    ContentId = x.Id,
                    Language = x.Configuration.Language,
                    Title = x.Name,
                    State = "PUBLISHED",
                    Published = true,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt,
                    Type = ContentTypes.Form,
                    EventType = x.EventType
                }));
            }
        }
        
        var marketingEmails = await OnMarketingEmailsCreatedOrUpdated(request, languageRequest);
        if (marketingEmails.FlyBird && marketingEmails.Result != null)
        {
            if(contentTypesFilter.ContentTypes == null || contentTypesFilter.ContentTypes.Contains(ContentTypes.Email))
            {
                metadata.AddRange(marketingEmails.Result.Select(x => new MetadataPollingDto
                {
                    ContentId = x.Id,
                    Language = x.Language,
                    Title = x.Name,
                    State = x.State,
                    Published = x.IsPublished,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt ?? DateTime.MinValue,
                    Type = ContentTypes.Email,
                    EventType = x.EventType,
                    Subject = x.Subject
                }));
            }
        }

        if (contentTypesFilter.Published == true)
        {
            metadata = metadata.Where(x => x.Published).ToList();
        }

        return new()
        {
            FlyBird = metadata.Any(),
            Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
            Result = metadata
        };
    }
    
    [PollingEvent("On blog post created or updated", Description = "Triggered for blog posts created or updated since the previous poll. Each blog post starts its own flight"), MultipleEvents]
    public async Task<PollingEventResponse<PageMemory, List<BlogPostPollingDto>>>
        OnBlogPostsCreatedOrUpdated(PollingEventRequest<PageMemory> request,
            [PollingEventParameter] LanguageRequest languageRequest)
    {
        if(request.Memory is null || request.Memory.LastPollingTime is null)
        {
            return new PollingEventResponse<PageMemory, List<BlogPostPollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        var createdBlogPosts = await GetAllBlogPosts(new SearchPagesRequest { CreatedAfter = request.Memory.LastPollingTime.Value });
        var updatedBlogPosts = await GetAllBlogPosts(new SearchPagesRequest { UpdatedAfter = request.Memory.LastPollingTime.Value });
        var blogPosts = createdBlogPosts.Items
            .Concat(updatedBlogPosts.Items)
            .Where(p => languageRequest.Language == null || p.Language == languageRequest.Language)
            .DistinctBy(x => x.Id)
            .ToList();
        
        if(blogPosts.Count == 0)
        {
            return new PollingEventResponse<PageMemory, List<BlogPostPollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        return new PollingEventResponse<PageMemory, List<BlogPostPollingDto>>
        {
            FlyBird = true,
            Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
            Result = blogPosts
        };
    }

    [PollingEvent("On site page created or updated", Description = "Triggered for site pages created or updated since the previous poll. Each page starts its own flight"), MultipleEvents]
    public async Task<PollingEventResponse<PageMemory, List<PagePollingDto>>>
        OnSitePageCreatedOrUpdated(PollingEventRequest<PageMemory> request,
            [PollingEventParameter] LanguageRequest languageRequest)
    {
        if(request.Memory is null || request.Memory.LastPollingTime is null)
        {
            return new PollingEventResponse<PageMemory, List<PagePollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        var created = await GetAllSitePages(new SearchPagesRequest { CreatedAfter = request.Memory.LastPollingTime.Value });
        var updated = await GetAllSitePages(new SearchPagesRequest { UpdatedAfter = request.Memory.LastPollingTime.Value });
        var pages = created.Items
            .Concat(updated.Items)
            .Where(p => languageRequest.Language == null || p.Language == languageRequest.Language)
            .DistinctBy(x => x.Id)
            .ToList();
        
        if(pages.Count == 0)
        {
            return new PollingEventResponse<PageMemory, List<PagePollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        return new PollingEventResponse<PageMemory, List<PagePollingDto>>
        {
            FlyBird = true,
            Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
            Result = pages
        };
    }

    [PollingEvent("On landing page created or updated",
        Description = "Triggered for landing pages created or updated since the previous poll. Each page starts its own flight"), MultipleEvents]
    public async Task<PollingEventResponse<PageMemory, List<PagePollingDto>>>
        OnLandingPageCreatedOrUpdated(PollingEventRequest<PageMemory> request,
            [PollingEventParameter] LanguageRequest languageRequest)
    {
        if(request.Memory is null || request.Memory.LastPollingTime is null)
        {
            return new PollingEventResponse<PageMemory, List<PagePollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        var created = await GetAllLandingPages(new SearchPagesRequest { CreatedAfter = request.Memory.LastPollingTime.Value });
        var updated = await GetAllLandingPages(new SearchPagesRequest { UpdatedAfter = request.Memory.LastPollingTime.Value });
        var pages = created.Items
            .Concat(updated.Items)
            .Where(p => languageRequest.Language == null || p.Language == languageRequest.Language)
            .DistinctBy(x => x.Id)
            .ToList();
        
        if(pages.Count == 0)
        {
            return new PollingEventResponse<PageMemory, List<PagePollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        return new PollingEventResponse<PageMemory, List<PagePollingDto>>
        {
            FlyBird = true,
            Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
            Result = pages
        };
    }
    
    [PollingEvent("On marketing form created or updated",
        Description = "Triggered for marketing forms created or updated since the previous poll. Each form starts its own flight"), MultipleEvents]
    public async Task<PollingEventResponse<PageMemory, List<MarketingFormPollingDto>>>
        OnMarketingFormsCreatedOrUpdated(PollingEventRequest<PageMemory> request,
            [PollingEventParameter] LanguageRequest languageRequest)
    {
        if(request.Memory is null || request.Memory.LastPollingTime is null)
        {
            return new PollingEventResponse<PageMemory, List<MarketingFormPollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        var created = await GetAllMarketingForms(new() { CreatedAfter = request.Memory.LastPollingTime.Value });
        var updated = await GetAllMarketingForms(new () { UpdatedAfter = request.Memory.LastPollingTime.Value });
        var forms = created.Items
            .Concat(updated.Items)
            .Where(p => languageRequest.Language == null || p.Configuration.Language == languageRequest.Language)
            .DistinctBy(x => x.Id)
            .ToList();
        
        if(forms.Count == 0)
        {
            return new PollingEventResponse<PageMemory, List<MarketingFormPollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        return new PollingEventResponse<PageMemory, List<MarketingFormPollingDto>>
        {
            FlyBird = true,
            Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
            Result = forms
        };
    }

    [PollingEvent("On marketing email created or updated",
        Description = "Triggered for marketing emails created or updated since the previous poll. Each email starts its own flight"), MultipleEvents]
    public async Task<PollingEventResponse<PageMemory, List<MarketingEmailPollingDto>>>
        OnMarketingEmailsCreatedOrUpdated(PollingEventRequest<PageMemory> request,
            [PollingEventParameter] LanguageRequest languageRequest)
    {
        if(request.Memory is null || request.Memory.LastPollingTime is null)
        {
            return new PollingEventResponse<PageMemory, List<MarketingEmailPollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        var created = await GetAllMarketingEmails(new() { CreatedAfter = request.Memory.LastPollingTime.Value });
        var updated = await GetAllMarketingEmails(new () { UpdatedAfter = request.Memory.LastPollingTime.Value });
        var emails = created.Items
            .Concat(updated.Items)
            .Where(p => languageRequest.Language == null || p.Language == languageRequest.Language)
            .DistinctBy(x => x.Id)
            .ToList();
        
        if(emails.Count == 0)
        {
            return new PollingEventResponse<PageMemory, List<MarketingEmailPollingDto>>
            {
                FlyBird = false,
                Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
                Result = null
            };
        }
        
        return new PollingEventResponse<PageMemory, List<MarketingEmailPollingDto>>
        {
            FlyBird = true,
            Memory = new PageMemory { LastPollingTime = DateTime.UtcNow },
            Result = emails
        };
    }
    
    private async Task<ListResponse<BlogPostPollingDto>> GetAllBlogPosts(SearchPagesRequest input)
    {
        var query = input.AsHubspotQuery();
        var endpoint = ApiEndpoints.BlogPostsSegment.WithQuery(query);

        var request = new HubspotRequest(endpoint, Method.Get, Creds);
        var response = await Client.Paginate<BlogPostWithTranslationsDto>(request);

        if (input.NotTranslatedInLanguage != null)
        {
            response = response.Where(p =>
                p.Translations == null ||
                p.Translations.Keys.All(key => key != input.NotTranslatedInLanguage.ToLower())).ToList();
        }

        return new ListResponse<BlogPostPollingDto>(response.Select(x => new BlogPostPollingDto(x, GetEventType(input.CreatedAfter))));
    }

    private async Task<ListResponse<PagePollingDto>> GetAllSitePages(SearchPagesRequest input)
    {
        var query = input.AsHubspotQuery();
        var endpoint = ApiEndpoints.SitePages.WithQuery(query);

        var request = new HubspotRequest(endpoint, Method.Get, Creds);
        var response = await Client.Paginate<GenericPageDto>(request);

        if (input.NotTranslatedInLanguage != null)
        {
            response = response.Where(p =>
                p.Translations == null ||
                p.Translations.Keys.All(key => key != input.NotTranslatedInLanguage.ToLower())).ToList();
        }

        return new ListResponse<PagePollingDto>(response.Select(x => new PagePollingDto(x, GetEventType(input.CreatedAfter))));
    }

    private async Task<ListResponse<PagePollingDto>> GetAllLandingPages(SearchPagesRequest input)
    {
        var query = input.AsHubspotQuery();
        var endpoint = ApiEndpoints.LandingPages.WithQuery(query);

        var request = new HubspotRequest(endpoint, Method.Get, Creds);
        var response = await Client.Paginate<GenericPageDto>(request);

        if (input.NotTranslatedInLanguage != null)
        {
            response = response.Where(p =>
                p.Translations == null ||
                p.Translations.Keys.All(key => key != input.NotTranslatedInLanguage.ToLower())).ToList();
        }

        return new ListResponse<PagePollingDto>(response.Select(x => new PagePollingDto(x, GetEventType(input.CreatedAfter))));
    }
    
    public async Task<ListResponse<MarketingFormPollingDto>> GetAllMarketingForms(TimeFilterRequest input)
    {
        var endpoint = $"{ApiEndpoints.MarketingFormsEndpoint}";
        var request = new HubspotRequest(endpoint, Method.Get, Creds);

        var result = await Client.Paginate<MarketingFormDto>(request);

        if (input.CreatedAfter.HasValue)
        {
            result = result.Where(x => x.CreatedAt > input.CreatedAfter.Value).ToList();
        }
        
        if (input.UpdatedAfter.HasValue)
        {
            result = result.Where(x => x.UpdatedAt > input.UpdatedAfter.Value).ToList();
        }

        if(input.CreatedAfter != null)
        {
            return new ListResponse<MarketingFormPollingDto>(result.Select(x => new MarketingFormPollingDto(x, CreatedPollingEvent)));
        }

        if(input.UpdatedAfter != null)
        {
            return new ListResponse<MarketingFormPollingDto>(result.Select(x => new MarketingFormPollingDto(x, UpdatedPollingEvent)));
        }

        return new ListResponse<MarketingFormPollingDto>(result.Select(x => new MarketingFormPollingDto(x, string.Empty)));
    }
    
    public async Task<ListResponse<MarketingEmailPollingDto>> GetAllMarketingEmails(SearchEmailsRequest input)
    {
        var query = input.AsHubspotQuery();
        var endpoint = $"{ApiEndpoints.MarketingEmailsEndpoint}".WithQuery(query);
        var request = new HubspotRequest(endpoint, Method.Get, Creds);

        var result = await Client.Paginate<MarketingEmailDto>(request);

        return new ListResponse<MarketingEmailPollingDto>(result.Select(x => new MarketingEmailPollingDto(x, GetEventType(input.CreatedAfter))));
    }

    private static string GetEventType(DateTime? createdAfter) =>
        createdAfter.HasValue ? CreatedPollingEvent : UpdatedPollingEvent;
}
