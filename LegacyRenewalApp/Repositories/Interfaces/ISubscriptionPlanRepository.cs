namespace LegacyRenewalApp.Repositories.Interfaces;

public interface ISubscriptionPlanRepository
{
    SubscriptionPlan GetByCode(string code);
}