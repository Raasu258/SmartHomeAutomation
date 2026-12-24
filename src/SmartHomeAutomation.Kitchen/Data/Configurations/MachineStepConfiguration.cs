using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartHomeAutomation.Kitchen.Domain.Entities;
using SmartHomeAutomation.SharedKernel;

namespace SmartHomeAutomation.Kitchen.Data.Configurations;

internal sealed class MachineStepConfiguration : IEntityTypeConfiguration<MachineStep>
{
    public void Configure(EntityTypeBuilder<MachineStep> builder)
    {
        builder.ToTable("MachineSteps");
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Unit).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Instruction).HasMaxLength(MachineStep.MaxInstructionLength);
        builder.Property(s => s.Amount).HasPrecision(Quantity.Precision, Quantity.Scale);
    }
}
