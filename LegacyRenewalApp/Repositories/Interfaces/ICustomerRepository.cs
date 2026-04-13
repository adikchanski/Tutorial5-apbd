namespace LegacyRenewalApp.Repositories.Interfaces;

public interface ICustomerRepository
{
    Customer GetById(int customerId);
}