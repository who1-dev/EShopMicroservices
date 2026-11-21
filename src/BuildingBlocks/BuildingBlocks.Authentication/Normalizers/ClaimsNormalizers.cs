namespace BuildingBlocks.Authentication.Normalizers;

// One place that maps Authentication:Provider to its normalizer, so the services
// (AddEshopAuthentication) and the gateway BFF always normalize claims the same way
public static class ClaimsNormalizers
{
    public static IClaimsNormalizer For(string provider) => provider switch
    {
        "Keycloak" => new KeycloakNormalizer(),
        "Cognito"  => new CognitoNormalizer(),
        "EntraId"  => new EntraIdNormalizer(),
        _ => throw new InvalidOperationException(
            $"Unknown auth provider '{provider}'. Use Keycloak, Cognito or EntraId.")
    };
}
