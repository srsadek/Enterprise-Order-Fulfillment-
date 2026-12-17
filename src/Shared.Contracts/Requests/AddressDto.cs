using System;
using System.Collections.Generic;
using System.Text;

namespace Shared.Contracts.Requests
{
    public record AddressDto(
    string Street,
    string City,
    string State,
    string PostalCode,
    string Country);

}
