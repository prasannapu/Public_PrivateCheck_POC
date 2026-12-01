# Public-to-Private Migration Guide

This guide moves the **outbound dependencies** of AzurePrivateNetworkingLab from public Azure service endpoints to private IP addresses. The API's App Service URL stays public. Making the web app itself private for inbound clients is a separate App Service Private Endpoint design.

## Networking terms

### VNet

An Azure Virtual Network is a private IP network boundary in Azure. Resources connected to it can communicate using private addresses according to routing, network security groups, and service configuration. A VNet has an address space, such as `10.20.0.0/16`, which should not overlap with networks that must connect to it.

### Subnet

A subnet is a smaller address range inside a VNet, such as `10.20.1.0/26`. Subnets provide a placement and policy boundary. App Service VNet integration and private endpoints have different subnet requirements, so use separate subnets for them.

### VNet Integration

Regional VNet integration connects an App Service app's **outbound** traffic to a subnet in a VNet. It lets the app reach private endpoints and other VNet resources. It does not give the App Service a private inbound address and does not, by itself, make a PaaS service private. The integration subnet must be delegated to `Microsoft.Web/serverFarms` and dedicated to this use. Use an App Service plan/region that supports regional integration and size the subnet with scale-out and upgrade capacity in mind.

### Private Endpoint

A private endpoint is a network interface with a private IP in your subnet that maps to a specific Azure service resource and subresource. This lab creates a Key Vault `vault` endpoint and a Storage `blob` endpoint. The endpoint connection must be approved, and the service's public network access setting is controlled separately.

### Private DNS

Private DNS provides the normal service hostname with a private endpoint IP when queried from a linked VNet. Apps should keep using the standard URLs, such as `https://<vault>.vault.azure.net/` and `https://<account>.blob.core.windows.net/`; the SDK follows the DNS alias chain to a `privatelink` name. For this lab, link these zones to the VNet:

- `privatelink.vaultcore.azure.net`
- `privatelink.blob.core.windows.net`

The private DNS zone groups on the endpoints can maintain the required records. If using custom DNS servers, configure forwarding/resolution for Azure private DNS appropriately; merely linking a zone will not make a custom DNS server answer from it.

## Why these services need private endpoints

Private endpoints provide a private network path to Key Vault and Blob Storage, allowing public network access to be disabled after migration. They do not replace identity authorization: the App Service managed identity still needs `Key Vault Secrets User` and `Storage Blob Data Contributor`. The endpoint also does not automatically disable public access. Private Link is the access path; the service firewall/public network setting determines whether its public path remains usable.

The lab uses HTTPS SDK clients with Entra ID credentials and ordinary service FQDNs. Correct DNS is essential: hard-coding private IPs bypasses normal service routing and certificate/endpoint behavior and is not supported.

## Before migration

1. Confirm public mode works: health returns all `Connected`; get a known test secret; upload, list, and download a file.
2. Confirm the App Service system-assigned identity and both data-plane role assignments are correct.
3. Confirm App Service plan and app region support regional VNet integration.
4. Choose a non-overlapping VNet address space and two subnets. Use a dedicated delegated integration subnet (commonly `/26` or larger) and a separate private endpoint subnet. Check available IP space and endpoint subnet policies against your organization's network standards.
5. Ensure NSGs, user-defined routes, firewalls, and custom DNS allow the app to reach endpoint IPs on TCP 443 and resolve the service names.
6. Keep public access enabled during setup so a bad private DNS or route does not interrupt the working lab.

## Migration sequence

### 1. Create the VNet and subnets

Create the VNet in a region supported for the App Service integration. Create an integration subnet delegated to `Microsoft.Web/serverFarms`; keep the private endpoint subnet separate and not delegated. In the portal, the delegation is set on the subnet. With Azure CLI, create a delegated subnet using `--delegations Microsoft.Web/serverFarms` where available. Use a separate subnet for endpoints.

### 2. Create private DNS zones and link them

Create the two zones listed above and link each to the VNet with auto-registration disabled. A private DNS zone link is scoped to a VNet; link any other client VNets that must resolve these endpoints too. With custom DNS, make sure clients query a resolver that can resolve/link those zones, commonly using Azure DNS Private Resolver or conditional forwarding.

### 3. Create the Key Vault private endpoint

Create a private endpoint in the endpoint subnet for the vault resource, selecting the `vault` subresource. Approve the connection (or wait for approval where the endpoint is in another subscription/tenant). Associate a private DNS zone group for `privatelink.vaultcore.azure.net`. Verify the zone contains the vault record pointing to the endpoint's private IP.

### 4. Create the Blob private endpoint

Create a private endpoint for the storage account's `blob` subresource in the endpoint subnet. Associate a DNS zone group for `privatelink.blob.core.windows.net`. If the app also accesses other storage services (such as Files, Queue, or Table), each service needs its own subresource/endpoint and matching DNS zone; this sample only uses Blob.

### 5. Integrate App Service with the VNet

In App Service **Networking > VNet integration**, add the integration subnet. It must be in the app's region for regional integration and be delegated to `Microsoft.Web/serverFarms`. Wait for integration to complete. App Service continues to use the regular Key Vault and Blob URLs; DNS should now direct those names through the private link. When custom routes or firewalls are used, verify private endpoint traffic is routed correctly. `WEBSITE_VNET_ROUTE_ALL` is generally not required solely to reach RFC1918 private endpoints, but may be needed for your forced-tunnel/route-all design; apply it only with appropriate outbound routes and DNS.

### 6. Validate private DNS and connectivity before disabling public access

Use an in-VNet VM or a diagnostic console/container that uses the same DNS path to inspect resolution. The service FQDN must resolve through its `privatelink` alias to the private endpoint IP. Confirm that address belongs to the endpoint subnet. Check endpoint state is **Approved** and TCP 443 is permitted.

Then test from the App Service: call `/api/health`, get `LabGreeting`, and upload/list/download a file. Review App Service logs and Application Insights dependency telemetry. If available, use App Service SSH/Kudu diagnostics to inspect DNS from the app's runtime environment. A test from an unrelated laptop only validates that laptop's DNS/network path, not the App Service VNet integration.

### 7. Disable public network access

After private-path tests pass, set Key Vault and Storage **Public network access** to Disabled. This setting is independent for each service. Run the full endpoint validation again. From a client outside the VNet, direct public service data access should now fail; the public App Service API can still work because its outbound calls enter the VNet through integration.

### 8. Keep validating and document rollback

Watch dependency failures, request latency, DNS, and endpoint health. Preserve the role assignments. If the app loses access, re-enable public network access temporarily while fixing the private path, then repeat validation before disabling it again.

## Common failures when DNS is missing or wrong

- The SDK continues to resolve the normal hostname to a public IP. With public access disabled, requests time out or fail with network errors.
- The hostname resolves to an incorrect private IP, often from a stale/manual DNS record, and TLS or service requests fail.
- The `privatelink` zone was created but not linked to the VNet, or the private endpoint has no DNS zone group/record.
- A custom DNS server answers queries but does not forward private zone queries to a resolver that can see Azure Private DNS.
- Only one service zone was linked: Key Vault works while Blob Storage fails, or vice versa.
- The app uses a custom DNS configuration that App Service cannot reach, or the DNS server is not reachable from the integration subnet.

Check the canonical service FQDN and its complete CNAME/address chain from the app's VNet DNS context. Avoid testing only the `privatelink` name directly; the SDK uses the normal service hostname.

## Common failures when VNet Integration is missing

- A private DNS answer exists in the VNet, but App Service is not attached to that VNet/subnet, so it cannot route to the private endpoint.
- App Service was integrated with a different VNet than the one linked to the private DNS zone.
- Integration subnet lacks `Microsoft.Web/serverFarms` delegation, is too small/out of addresses, or is shared with incompatible resources.
- An NSG, route table, NVA, or firewall blocks traffic from integration to endpoint TCP 443 or mishandles the return path.
- The App Service plan/region does not support the selected integration mode.
- Forced tunneling sends endpoint traffic to an appliance without a route/allow rule; route-all settings were enabled without planning routes.

Private DNS alone is not a network path, and VNet integration alone does not create private endpoints or private DNS records. All three pieces—endpoint, working DNS, and outbound VNet integration—must work together, while RBAC authorizes the data operation.

## Troubleshooting checklist

1. Is each endpoint connection approved and in the expected subnet?
2. Does the app's DNS context resolve the normal service hostname to the endpoint's private IP?
3. Is the expected private DNS zone linked to the app's VNet and populated with the correct record?
4. Can the integration subnet route to the endpoint on 443, including return traffic?
5. Is App Service VNet integration healthy and using the VNet that owns/links the DNS zones?
6. Does managed identity still have the right data-plane role at the correct scope? Allow for role propagation.
7. Do Application Insights and app logs show DNS/network failures (often timeout/name resolution) or authorization failures (often 403)? Network and identity issues require different fixes.
8. After a DNS/network change, restart the app if needed to clear resolver/client connection state, then retest all operations.
