# About

Mostly done by ai.

Study project about parcels api. Using postgresql as db.

There is a seeding file with fake data (its kinda bad, parcel and tracking events mismatch, like parcel status is Delivered but its last event is HeldAtFacility), and using --seed argument you can seed db with it, tests do seed testcontainer.

All tests were written by ai, I manually checked only `AddressesTests.cs`.

Two kinds of pagination used, offset limit and cursor based.

It has fake timezone detection code, and a bunch of other stuff as well.

There are testcontainer integration tests for controllers. **Logging in tests is disabled**.

You can checkout `/scalar` url to see openapi stuff.

For development you can run podman (or docker) to create postgres container:
```
podman run --name parceltracking-db   -e POSTGRES_USER=parcel   -e POSTGRES_PASSWORD=parcel123 --replace   -e POSTGRES_DB=parceltracking   -p 5432:5432   postgres:17
```

It is likely that some dependencies are unused.

I think I needed more `required` on properties of dtos for type safety.

**ParcelTracking.Api.http** is done by ai and wasn't tested.

## Notable changes since demo:

### Fixed bug with incorrect tostring of parcelstatusrules.

in `DeliveryConfirmationService`

before:
```csharp
$"Parcel must be in status: {ParcelStatusRules.GetAllowedTransitions(parcel.Status)}"
```

after:
```csharp
$"Parcel must be in status: {string.Join(", ", ParcelStatusRules.GetAllowedTransitions(parcel.Status))}"
```

## Secrets: Api key and pg connection

There is no proper way to store secrets, so they are just stored in config files that git ignores.

You need to set them in two places. For both files examples are provided, look for files that end with `.example`.

1. `http-client.private.env.json`
```
{
  "dev": {
    "apiKey": "dev-test-key-12345",
    "baseUrl": "http://localhost:5068"
  }
}
```

2. `appsettings.Development.json`
```
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=parceltracking;Username=parcel;Password=parcel123"
  },
  "Authentication": {
    "ApiKey": "dev-test-key-12345"
  }
}
```
