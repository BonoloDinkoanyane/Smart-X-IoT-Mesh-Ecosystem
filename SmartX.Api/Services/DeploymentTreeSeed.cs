using SmartX.Api.Models;

namespace SmartX.Api.Services;

// Builds a fixed demo deployment hierarchy: one facility containing a zone,
// containing a sub-zone. In a production system this would come from an
// admin UI or storage
public static class DeploymentTreeSeed
{
    public static DeploymentNode BuildDefaultTree()
    {
        var zone1 = new DeploymentNode("Zone 1");
        zone1.Children.Add(new DeploymentNode("Sub-Zone A"));
        zone1.Children.Add(new DeploymentNode("Sub-Zone B"));

        var zone2 = new DeploymentNode("Zone 2");
        zone2.Children.Add(new DeploymentNode("Sub-Zone C"));

        var facilityA = new DeploymentNode("Facility A");
        facilityA.Children.Add(zone1);
        facilityA.Children.Add(zone2);

        return facilityA;
    }
}
