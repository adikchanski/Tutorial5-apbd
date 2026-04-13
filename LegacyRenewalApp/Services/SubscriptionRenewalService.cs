using System;
using LegacyRenewalApp.Billing;
using LegacyRenewalApp.Repositories.Interfaces;

namespace LegacyRenewalApp
{
    public class SubscriptionRenewalService
    {
        private readonly ICustomerRepository _customerRepo = new CustomerRepository();
        private readonly ISubscriptionPlanRepository _planRepo = new SubscriptionPlanRepository();
        private readonly IBillingGateway _billing = new BillingGateway();

        private readonly DiscountCalculator _discount = new DiscountCalculator();
        private readonly SupportFeeCalculator _support = new SupportFeeCalculator();
        private readonly PaymentFeeCalculator _payment = new PaymentFeeCalculator();
        private readonly TaxCalculator _tax = new TaxCalculator();
        private readonly RenewalRequestValidator _validator = new RenewalRequestValidator();

        public RenewalInvoice CreateRenewalInvoice(
            int customerId,
            string planCode,
            int seatCount,
            string paymentMethod,
            bool includePremiumSupport,
            bool useLoyaltyPoints)
        {
            _validator.Validate(customerId, planCode, seatCount, paymentMethod);

            var customer = _customerRepo.GetById(customerId);
            var plan = _planRepo.GetByCode(planCode.ToUpperInvariant());

            if (!customer.IsActive)
                throw new InvalidOperationException("Inactive customers cannot renew subscriptions");

            decimal baseAmount = (plan.MonthlyPricePerSeat * seatCount * 12m) + plan.SetupFee;

            var (discount, notes) = _discount.Calculate(customer, plan, seatCount, useLoyaltyPoints, baseAmount);

            decimal subtotal = baseAmount - discount;
            if (subtotal < 300m)
            {
                subtotal = 300m;
                notes += "minimum discounted subtotal applied; ";
            }

            var (supportFee, supportNotes) = _support.Calculate(plan.Code, includePremiumSupport);
            notes += supportNotes;

            var (paymentFee, paymentNotes) = _payment.Calculate(paymentMethod.ToUpperInvariant(), subtotal + supportFee);
            notes += paymentNotes;

            decimal taxRate = _tax.GetRate(customer.Country);
            decimal taxBase = subtotal + supportFee + paymentFee;
            decimal taxAmount = taxBase * taxRate;

            decimal finalAmount = taxBase + taxAmount;
            if (finalAmount < 500m)
            {
                finalAmount = 500m;
                notes += "minimum invoice amount applied; ";
            }

            var invoice = new RenewalInvoice
            {
                InvoiceNumber = $"INV-{DateTime.UtcNow:yyyyMMdd}-{customerId}-{plan.Code}",
                CustomerName = customer.FullName,
                PlanCode = plan.Code,
                PaymentMethod = paymentMethod.ToUpperInvariant(),
                SeatCount = seatCount,
                BaseAmount = Math.Round(baseAmount, 2),
                DiscountAmount = Math.Round(discount, 2),
                SupportFee = Math.Round(supportFee, 2),
                PaymentFee = Math.Round(paymentFee, 2),
                TaxAmount = Math.Round(taxAmount, 2),
                FinalAmount = Math.Round(finalAmount, 2),
                Notes = notes.Trim(),
                GeneratedAt = DateTime.UtcNow
            };

            _billing.SaveInvoice(invoice);

            if (!string.IsNullOrWhiteSpace(customer.Email))
            {
                _billing.SendEmail(
                    customer.Email,
                    "Subscription renewal invoice",
                    $"Hello {customer.FullName}, your renewal for plan {plan.Code} has been prepared. Final amount: {invoice.FinalAmount:F2}.");
            }

            return invoice;
        }
    }
}